using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using PromptCards.Messaging.Outbox;
using PromptCards.Messaging.UnitTests.TestModules;

namespace PromptCards.Messaging.UnitTests;

public class OutboxPublisherTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    private readonly FakeMessageSender _sender = new();

    [Fact]
    public async Task Sends_unsent_messages_oldest_first_and_marks_them_sent()
    {
        await using var services = CreateServices();
        var later = await services.SaveWidgetAsync(Guid.NewGuid(), Now.AddMinutes(1));
        var earlier = await services.SaveWidgetAsync(Guid.NewGuid(), Now);

        var result = await PublishAsync(services);

        Assert.Equal(new PublishResult(2, 0), result);
        Assert.Equal(
            [earlier.OwnerId, later.OwnerId],
            _sender.Sent.Select(message => message.UserId!.Value));
        Assert.All(await OutboxAsync(services), message =>
        {
            Assert.NotNull(message.SentAt);
            Assert.Equal(1, message.Attempts);
        });
    }

    [Fact]
    public async Task Sent_messages_are_not_sent_again()
    {
        await using var services = CreateServices();
        await services.SaveWidgetAsync(Guid.NewGuid(), Now);
        await PublishAsync(services);

        var result = await PublishAsync(services);

        Assert.Equal(new PublishResult(0, 0), result);
        Assert.Single(_sender.Sent);
    }

    [Fact]
    public async Task A_failed_send_leaves_the_message_unsent_and_counts_the_attempt()
    {
        await using var services = CreateServices();
        await services.SaveWidgetAsync(Guid.NewGuid(), Now);
        _sender.Fail = true;

        var result = await PublishAsync(services);

        Assert.Equal(new PublishResult(0, 1), result);
        var message = Assert.Single(await OutboxAsync(services));
        Assert.Null(message.SentAt);
        Assert.Equal(1, message.Attempts);
    }

    [Fact]
    public async Task A_message_sent_but_not_marked_is_sent_again_with_the_same_id()
    {
        await using var services = CreateServices();
        await services.SaveWidgetAsync(Guid.NewGuid(), Now);
        _sender.FailAfterSending = true;
        await PublishAsync(services);
        _sender.FailAfterSending = false;

        await PublishAsync(services);

        Assert.Equal(2, _sender.Sent.Count);
        Assert.Equal(_sender.Sent[0].Id, _sender.Sent[1].Id);
        Assert.NotNull(Assert.Single(await OutboxAsync(services)).SentAt);
    }

    private ServiceProvider CreateServices() =>
        InMemoryTestModules.Create(services => services.AddSingleton<IMessageSender>(_sender));

    private static Task<PublishResult> PublishAsync(IServiceProvider services) =>
        ActivatorUtilities.CreateInstance<OutboxPublisher<WidgetsDbContext>>(services).PublishPendingAsync(TestContext.Current.CancellationToken);

    private static Task<List<OutboxMessage>> OutboxAsync(IServiceProvider services) =>
        services.WidgetsAsync(context => context.Set<OutboxMessage>().ToListAsync());
}
