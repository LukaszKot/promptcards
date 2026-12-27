using PromptCards.Identity.Contracts;
using PromptCards.SharedKernel.Messaging;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Application;

public sealed class CreateDefaultDeckAndPreset : IIntegrationEventHandler<UserCreatedEvent>
{
    public Task<Result> HandleAsync(UserCreatedEvent integrationEvent, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
