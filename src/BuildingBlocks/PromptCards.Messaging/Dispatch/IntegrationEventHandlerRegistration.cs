using PromptCards.SharedKernel.Results;

namespace PromptCards.Messaging.Dispatch;

public abstract class IntegrationEventHandlerRegistration
{
    private protected IntegrationEventHandlerRegistration()
    {
    }

    internal abstract string EventType { get; }

    internal abstract string HandlerName { get; }

    internal abstract object? Read(string payload);

    internal abstract Task<Result> HandleAsync(
        IServiceProvider services,
        Guid messageId,
        object integrationEvent,
        CancellationToken cancellationToken);
}
