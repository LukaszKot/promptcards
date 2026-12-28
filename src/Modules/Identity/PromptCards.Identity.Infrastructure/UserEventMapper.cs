using PromptCards.Identity.Contracts;
using PromptCards.Identity.Domain.Events;
using PromptCards.Identity.Infrastructure.Persistence;
using PromptCards.Messaging.Outbox;
using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Messaging;

namespace PromptCards.Identity.Infrastructure;

internal sealed class UserEventMapper : IIntegrationEventMapper<IdentityDbContext>
{
    public IEnumerable<IIntegrationEvent> Map(IDomainEvent domainEvent) => domainEvent switch
    {
        UserCreated created => [new UserCreatedEvent(created.UserId.Value, created.OccurredAt)],
        _ => [],
    };
}
