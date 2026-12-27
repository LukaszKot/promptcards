using PromptCards.SharedKernel.Messaging;

namespace PromptCards.Messaging.Tests.TestModules;

public sealed record WidgetCreatedEvent(Guid WidgetId, Guid OwnerId) : IIntegrationEvent<WidgetCreatedEvent>
{
    public static string EventType => "test.widget-created";

    Guid? IIntegrationEvent.UserId => OwnerId;
}
