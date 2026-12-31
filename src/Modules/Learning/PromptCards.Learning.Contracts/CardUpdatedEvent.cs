using PromptCards.SharedKernel.Messaging;

namespace PromptCards.Learning.Contracts;

public sealed record CardUpdatedEvent(Guid CardId, Guid UserId, CardVersion Before, CardVersion After, DateTimeOffset OccurredAt) : IIntegrationEvent<CardUpdatedEvent>
{
    public static string EventType => "learning.card-updated";

    Guid? IIntegrationEvent.UserId => UserId;
}
