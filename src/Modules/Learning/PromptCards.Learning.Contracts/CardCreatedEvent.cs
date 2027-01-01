using PromptCards.SharedKernel.Messaging;

namespace PromptCards.Learning.Contracts;

public sealed record CardCreatedEvent(Guid CardId, Guid UserId, CardVersion Card, DateTimeOffset OccurredAt) : IIntegrationEvent<CardCreatedEvent>
{
    public static string EventType => "learning.card-created";

    Guid? IIntegrationEvent.UserId => UserId;
}
