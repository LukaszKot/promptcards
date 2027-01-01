using System.Text.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using PromptCards.Messaging.Dispatch;
using PromptCards.Messaging.Inbox;
using PromptCards.Messaging.Outbox;
using PromptCards.Messaging.UnitTests.TestModules;

namespace PromptCards.Messaging.UnitTests;

public class IntegrationEventDispatcherTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid WidgetId = Guid.NewGuid();

    [Fact]
    public async Task Runs_every_handler_for_the_type_and_completes()
    {
        await using var services = CreateServices(s => s
            .AddJournalHandler<RecordingHandler>()
            .AddJournalHandler<SecondRecordingHandler>());

        var outcome = await DispatchAsync(services, Message());

        Assert.Equal(DispatchOutcome.Completed, outcome);
        Assert.Equal(
            [nameof(RecordingHandler), nameof(SecondRecordingHandler)],
            (await HandledAsync(services)).Select(handled => handled.Handler).Order());
    }

    [Fact]
    public async Task Each_handler_runs_under_the_message_user()
    {
        await using var services = CreateServices(s => s
            .AddJournalHandler<RecordingHandler>()
            .AddJournalHandler<SecondRecordingHandler>());

        await DispatchAsync(services, Message());

        Assert.All(await HandledAsync(services), handled => Assert.Equal(UserId, handled.UserId));
    }

    [Fact]
    public async Task A_message_without_a_user_runs_without_one()
    {
        await using var services = CreateServices(s => s
            .AddJournalHandler<RecordingHandler>());

        await DispatchAsync(services, Message() with { UserId = null });

        Assert.Null(Assert.Single(await HandledAsync(services)).UserId);
    }

    [Fact]
    public async Task A_duplicate_message_runs_each_handler_once()
    {
        await using var services = CreateServices(s => s
            .AddJournalHandler<RecordingHandler>());
        var message = Message();

        await DispatchAsync(services, message);
        var outcome = await DispatchAsync(services, message);

        Assert.Equal(DispatchOutcome.Completed, outcome);
        Assert.Single(await HandledAsync(services));
    }

    [Fact]
    public async Task A_failing_handler_leaves_the_message_unsettled_and_the_others_still_run()
    {
        await using var services = CreateServices(s => s
            .AddJournalHandler<FailingHandler>()
            .AddJournalHandler<RecordingHandler>());

        var outcome = await DispatchAsync(services, Message());

        Assert.Equal(DispatchOutcome.Unsettled, outcome);
        Assert.Equal(nameof(RecordingHandler), Assert.Single(await HandledAsync(services)).Handler);
    }

    [Fact]
    public async Task A_throwing_handler_leaves_the_message_unsettled()
    {
        await using var services = CreateServices(s => s
            .AddJournalHandler<ThrowingHandler>());

        Assert.Equal(DispatchOutcome.Unsettled, await DispatchAsync(services, Message()));
    }

    [Fact]
    public async Task A_redelivery_after_a_failure_runs_only_the_handlers_that_had_not_succeeded()
    {
        await using var services = CreateServices(s => s
            .AddSingleton<FlakySwitch>()
            .AddJournalHandler<RecordingHandler>()
            .AddJournalHandler<FlakyHandler>());
        var message = Message();

        Assert.Equal(DispatchOutcome.Unsettled, await DispatchAsync(services, message));
        Assert.Equal(DispatchOutcome.Completed, await DispatchAsync(services, message));

        Assert.Equal(
            [nameof(FlakyHandler), nameof(RecordingHandler)],
            (await HandledAsync(services)).Select(handled => handled.Handler).Order());
        Assert.Equal(2, await services.JournalAsync(context => context.Set<InboxMessage>().CountAsync()));
    }

    [Fact]
    public async Task A_type_without_handlers_is_left_in_the_queue()
    {
        await using var services = CreateServices(s => s
            .AddJournalHandler<RecordingHandler>());

        var outcome = await DispatchAsync(services, Message() with { Type = "test.something-else" });

        Assert.Equal(DispatchOutcome.Unsettled, outcome);
        Assert.Empty(await HandledAsync(services));
    }

    [Theory]
    [InlineData("payload")]
    [InlineData("missing fields")]
    [InlineData("message ID")]
    [InlineData("user ID")]
    [InlineData("empty user ID")]
    public async Task An_unreadable_message_is_dead_lettered_without_running_handlers(string broken)
    {
        await using var services = CreateServices(s => s
            .AddJournalHandler<RecordingHandler>());
        var message = broken switch
        {
            "payload" => Message() with { Payload = "{not json" },
            "missing fields" => Message() with { Payload = "{}" },
            "message ID" => Message() with { MessageId = "not-a-guid" },
            "user ID" => Message() with { UserId = "not-a-guid" },
            _ => Message() with { UserId = Guid.Empty.ToString() },
        };

        var outcome = await DispatchAsync(services, message);

        Assert.Equal(DispatchOutcome.DeadLettered, outcome);
        Assert.Empty(await HandledAsync(services));
    }

    [Fact]
    public async Task A_payload_left_in_the_outbox_is_read_from_there()
    {
        await using var services = CreateServices(s => s.AddJournalHandler<RecordingHandler>());
        var widget = await services.SaveWidgetAsync(UserId, DateTimeOffset.UnixEpoch);
        var stored = await services.WidgetsAsync(context => context.Set<OutboxMessage>().SingleAsync());

        var outcome = await DispatchAsync(services, Message() with { MessageId = stored.Id.ToString(), Payload = "", PayloadInOutbox = true });

        Assert.Equal(DispatchOutcome.Completed, outcome);
        Assert.Equal(widget.Id, Assert.Single(await HandledAsync(services)).WidgetId);
    }

    [Fact]
    public async Task A_payload_missing_from_the_outbox_is_dead_lettered()
    {
        await using var services = CreateServices(s => s.AddJournalHandler<RecordingHandler>());

        var outcome = await DispatchAsync(services, Message() with { Payload = "", PayloadInOutbox = true });

        Assert.Equal(DispatchOutcome.DeadLettered, outcome);
        Assert.Empty(await HandledAsync(services));
    }

    private static ServiceProvider CreateServices(Action<IServiceCollection> configure) =>
        InMemoryTestModules.Create(configure);

    private static IncomingMessage Message() =>
        new(
            Guid.NewGuid().ToString(),
            WidgetCreatedEvent.EventType,
            UserId.ToString(),
            JsonSerializer.Serialize(new WidgetCreatedEvent(WidgetId, UserId), JsonSerializerOptions.Web));

    private static Task<DispatchOutcome> DispatchAsync(IServiceProvider services, IncomingMessage message) =>
        services.GetRequiredService<IntegrationEventDispatcher>().DispatchAsync(message, TestContext.Current.CancellationToken);

    private static Task<List<JournalEntry>> HandledAsync(IServiceProvider services) =>
        services.JournalAsync(context => context.Entries.ToListAsync());
}
