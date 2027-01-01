using PromptCards.SharedKernel.Messaging;

namespace PromptCards.Learning.Contracts;

public sealed record CardDeletedEvent(Guid CardId, Guid UserId, CardVersion Card, DateTimeOffset OccurredAt) : IIntegrationEvent<CardDeletedEvent>
{
    public static string EventType => "learning.card-deleted";

    Guid? IIntegrationEvent.UserId => UserId;
}
