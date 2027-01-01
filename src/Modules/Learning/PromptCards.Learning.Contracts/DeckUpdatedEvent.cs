using PromptCards.SharedKernel.Messaging;

namespace PromptCards.Learning.Contracts;

public sealed record DeckUpdatedEvent(Guid DeckId, Guid UserId, DeckVersion Before, DeckVersion After, DateTimeOffset OccurredAt) : IIntegrationEvent<DeckUpdatedEvent>
{
    public static string EventType => "learning.deck-updated";

    Guid? IIntegrationEvent.UserId => UserId;
}
