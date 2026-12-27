using Microsoft.EntityFrameworkCore;

using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Messaging;

namespace PromptCards.Messaging.Outbox;

public interface IIntegrationEventMapper<TContext>
    where TContext : DbContext
{
    IEnumerable<IIntegrationEvent> Map(IDomainEvent domainEvent);
}
