using PromptCards.Messaging.Outbox;
using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Messaging;

namespace PromptCards.Messaging.UnitTests.TestModules;

public sealed class WidgetEventMapper : IIntegrationEventMapper<WidgetsDbContext>
{
    public IEnumerable<IIntegrationEvent> Map(IDomainEvent domainEvent) => domainEvent switch
    {
        WidgetCreated created => [new WidgetCreatedEvent(created.WidgetId, created.OwnerId)],
        _ => [],
    };
}
