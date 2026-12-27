using PromptCards.SharedKernel.Results;

namespace PromptCards.SharedKernel.Messaging;

public interface IIntegrationEventHandler<in TEvent>
    where TEvent : IIntegrationEvent
{
    Task<Result> HandleAsync(TEvent integrationEvent, CancellationToken cancellationToken);
}
