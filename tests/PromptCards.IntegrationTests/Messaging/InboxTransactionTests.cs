using System.Text.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using PromptCards.Messaging;
using PromptCards.Messaging.Dispatch;
using PromptCards.Messaging.Inbox;
using PromptCards.Messaging.UnitTests.TestModules;

namespace PromptCards.IntegrationTests.Messaging;

[Collection(MessagingCollection.Name)]
public class InboxTransactionTests(SqlServerFixture sqlServer)
{
    private static readonly Guid UserId = Guid.NewGuid();

    [Fact]
    public async Task A_duplicate_message_runs_the_handler_once()
    {
        var database = await MessagingDatabase.CreateAsync(sqlServer);
        await using var services = database.CreateServices(s => s
            .AddJournalHandler<RecordingHandler>());
        var message = Message();

        await DispatchAsync(services, message);
        await DispatchAsync(services, message);

        Assert.Single(await services.JournalAsync(c => c.Entries.ToListAsync()));
        Assert.Single(await services.JournalAsync(c => c.Set<InboxMessage>().ToListAsync()));
    }

    [Fact]
    public async Task A_failed_handler_commits_nothing_it_saved()
    {
        var database = await MessagingDatabase.CreateAsync(sqlServer);
        await using var services = database.CreateServices(s => s
            .AddJournalHandler<SavingThenFailingHandler>());

        Assert.Equal(DispatchOutcome.Unsettled, await DispatchAsync(services, Message()));

        Assert.Empty(await services.JournalAsync(c => c.Entries.ToListAsync()));
        Assert.Empty(await services.JournalAsync(c => c.Set<InboxMessage>().ToListAsync()));
    }

    [Fact]
    public async Task A_redelivery_runs_only_the_handler_that_failed()
    {
        var database = await MessagingDatabase.CreateAsync(sqlServer);
        await using var services = database.CreateServices(s => s
            .AddSingleton<FlakySwitch>()
            .AddJournalHandler<RecordingHandler>()
            .AddJournalHandler<FlakyHandler>());
        var message = Message();

        Assert.Equal(DispatchOutcome.Unsettled, await DispatchAsync(services, message));
        Assert.Equal(DispatchOutcome.Completed, await DispatchAsync(services, message));

        Assert.Equal(
            [nameof(FlakyHandler), nameof(RecordingHandler)],
            (await services.JournalAsync(c => c.Entries.ToListAsync())).Select(h => h.Handler).Order());
    }

    private static IncomingMessage Message() =>
        new(
            Guid.NewGuid().ToString(),
            WidgetCreatedEvent.EventType,
            UserId.ToString(),
            JsonSerializer.Serialize(new WidgetCreatedEvent(Guid.NewGuid(), UserId), JsonSerializerOptions.Web));

    private static Task<DispatchOutcome> DispatchAsync(IServiceProvider services, IncomingMessage message) =>
        services.GetRequiredService<IntegrationEventDispatcher>().DispatchAsync(message, TestContext.Current.CancellationToken);
}
