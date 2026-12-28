using PromptCards.SharedKernel.Messaging;
using PromptCards.SharedKernel.Results;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Messaging.UnitTests.TestModules;

public sealed class RecordingHandler(JournalDbContext context, UserContext user)
    : IIntegrationEventHandler<WidgetCreatedEvent>
{
    public Task<Result> HandleAsync(WidgetCreatedEvent integrationEvent, CancellationToken cancellationToken) =>
        Record(context, user, nameof(RecordingHandler), integrationEvent);

    internal static Task<Result> Record(JournalDbContext context, UserContext user, string handler, WidgetCreatedEvent integrationEvent)
    {
        context.Entries.Add(new JournalEntry(Guid.NewGuid(), handler, integrationEvent.WidgetId, user.Current?.Value));
        return Task.FromResult(Result.Success());
    }
}

public sealed class SecondRecordingHandler(JournalDbContext context, UserContext user)
    : IIntegrationEventHandler<WidgetCreatedEvent>
{
    public Task<Result> HandleAsync(WidgetCreatedEvent integrationEvent, CancellationToken cancellationToken) =>
        RecordingHandler.Record(context, user, nameof(SecondRecordingHandler), integrationEvent);
}

public sealed class FailingHandler : IIntegrationEventHandler<WidgetCreatedEvent>
{
    public static readonly Error Failure = new("test.failed", "The handler failed.");

    public Task<Result> HandleAsync(WidgetCreatedEvent integrationEvent, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Failure(Failure));
}

public sealed class ThrowingHandler : IIntegrationEventHandler<WidgetCreatedEvent>
{
    public Task<Result> HandleAsync(WidgetCreatedEvent integrationEvent, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("The handler threw.");
}

public sealed class FlakySwitch
{
    public bool FailNext { get; set; } = true;
}

public sealed class FlakyHandler(JournalDbContext context, UserContext user, FlakySwitch flaky)
    : IIntegrationEventHandler<WidgetCreatedEvent>
{
    public Task<Result> HandleAsync(WidgetCreatedEvent integrationEvent, CancellationToken cancellationToken)
    {
        if (flaky.FailNext)
        {
            flaky.FailNext = false;
            return Task.FromResult(Result.Failure(FailingHandler.Failure));
        }

        return RecordingHandler.Record(context, user, nameof(FlakyHandler), integrationEvent);
    }
}

public sealed class SavingThenFailingHandler(JournalDbContext context, UserContext user)
    : IIntegrationEventHandler<WidgetCreatedEvent>
{
    public async Task<Result> HandleAsync(WidgetCreatedEvent integrationEvent, CancellationToken cancellationToken)
    {
        await RecordingHandler.Record(context, user, nameof(SavingThenFailingHandler), integrationEvent);
        await context.SaveChangesAsync(cancellationToken);

        return Result.Failure(FailingHandler.Failure);
    }
}
