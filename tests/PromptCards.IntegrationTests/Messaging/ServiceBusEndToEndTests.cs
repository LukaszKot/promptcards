using System.Text.Json;

using Azure.Messaging.ServiceBus;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using PromptCards.Messaging;
using PromptCards.Messaging.Inbox;
using PromptCards.Messaging.Outbox;
using PromptCards.Messaging.UnitTests.TestModules;

namespace PromptCards.IntegrationTests.Messaging;

[Collection(MessagingCollection.Name)]
public class ServiceBusEndToEndTests(SqlServerFixture sqlServer, ServiceBusFixture serviceBus)
{
    private static readonly Guid OwnerId = Guid.NewGuid();

    [Fact]
    public async Task A_change_in_one_module_reaches_another_under_its_user()
    {
        var database = await MessagingDatabase.CreateAsync(sqlServer);
        await using var services = database.CreateServices(s => AddServiceBus(s, "delivery").AddJournalHandler<RecordingHandler>());

        await services.RunHostedServicesAsync(async () =>
        {
            var widget = await services.SaveWidgetAsync(OwnerId, DateTimeOffset.UtcNow);

            await OutboxIsSentAsync(services);
            await serviceBus.QueueIsEmptyAsync("delivery");
            var entry = Assert.Single(await EntriesAsync(services));
            Assert.Equal(widget.Id, entry.WidgetId);
            Assert.Equal(OwnerId, entry.UserId);
        });
    }

    [Fact]
    public async Task A_change_saved_in_an_explicit_transaction_is_sent_after_the_commit()
    {
        var database = await MessagingDatabase.CreateAsync(sqlServer);
        await using var services = database.CreateServices(s => AddServiceBus(s, "transaction").AddJournalHandler<RecordingHandler>());

        await services.RunHostedServicesAsync(async () =>
        {
            await services.WidgetsAsync(context => context.Database.CreateExecutionStrategy().ExecuteAsync(
                async cancellationToken =>
                {
                    await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
                    context.Widgets.Add(Widget.Create(OwnerId, DateTimeOffset.UtcNow));
                    await context.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                    return true;
                },
                TestContext.Current.CancellationToken));

            await OutboxIsSentAsync(services);
            await serviceBus.QueueIsEmptyAsync("transaction");
            Assert.Single(await EntriesAsync(services));
        });
    }

    [Fact]
    public async Task The_same_message_delivered_twice_has_one_effect()
    {
        var database = await MessagingDatabase.CreateAsync(sqlServer);
        await using var services = database.CreateServices(s => AddServiceBus(s, "redelivery").AddJournalHandler<RecordingHandler>());
        var messageId = Guid.NewGuid().ToString();
        await SendAsync("redelivery", messageId);
        await SendAsync("redelivery", messageId);

        await services.RunHostedServicesAsync(async () =>
        {
            await serviceBus.QueueIsEmptyAsync("redelivery");

            Assert.Single(await EntriesAsync(services));
            Assert.Single(await services.JournalAsync(context => context.Set<InboxMessage>().ToListAsync()));
        });
    }

    [Fact]
    public async Task When_one_handler_fails_only_that_handler_runs_again()
    {
        var database = await MessagingDatabase.CreateAsync(sqlServer);
        await using var services = database.CreateServices(s => AddServiceBus(s, "handler-failure")
            .AddSingleton<FlakySwitch>()
            .AddJournalHandler<RecordingHandler>()
            .AddJournalHandler<FlakyHandler>());

        await services.RunHostedServicesAsync(async () =>
        {
            await services.SaveWidgetAsync(OwnerId, DateTimeOffset.UtcNow);

            await OutboxIsSentAsync(services);
            await serviceBus.QueueIsEmptyAsync("handler-failure");
            Assert.Equal(
                [nameof(FlakyHandler), nameof(RecordingHandler)],
                (await EntriesAsync(services)).Select(entry => entry.Handler).Order());
        });
    }

    [Fact]
    public async Task A_stop_between_saving_and_sending_does_not_lose_the_event()
    {
        var database = await MessagingDatabase.CreateAsync(sqlServer);
        Guid widgetId;
        await using (var stopped = database.CreateServices())
        {
            widgetId = (await stopped.SaveWidgetAsync(OwnerId, DateTimeOffset.UtcNow)).Id;
        }

        await using var restarted = database.CreateServices(s => AddServiceBus(s, "restart").AddJournalHandler<RecordingHandler>());
        await restarted.RunHostedServicesAsync(async () =>
        {
            await OutboxIsSentAsync(restarted);
            await serviceBus.QueueIsEmptyAsync("restart");
            Assert.Equal(widgetId, Assert.Single(await EntriesAsync(restarted)).WidgetId);
        });
    }

    private IServiceCollection AddServiceBus(IServiceCollection services, string queue) =>
        services.AddPromptCardsMessaging(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ServiceBus:ConnectionString"] = serviceBus.ConnectionString,
                ["ServiceBus:QueueName"] = queue,
            })
            .Build());

    private async Task SendAsync(string queue, string messageId)
    {
        await using var client = new ServiceBusClient(serviceBus.ConnectionString);
        await using var sender = client.CreateSender(queue);
        var payload = JsonSerializer.Serialize(new WidgetCreatedEvent(Guid.NewGuid(), OwnerId), JsonSerializerOptions.Web);
        await sender.SendMessageAsync(
            new ServiceBusMessage(payload) { MessageId = messageId, Subject = WidgetCreatedEvent.EventType },
            TestContext.Current.CancellationToken);
    }

    private static Task OutboxIsSentAsync(IServiceProvider services) =>
        TestModuleServices.EventuallyAsync(() =>
            services.WidgetsAsync(context => context.Set<OutboxMessage>().AnyAsync(message => message.SentAt != null)));

    private static Task<List<JournalEntry>> EntriesAsync(IServiceProvider services) =>
        services.JournalAsync(context => context.Entries.ToListAsync());
}
