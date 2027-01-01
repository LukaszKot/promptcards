using PromptCards.SharedKernel.Messaging;

namespace PromptCards.Learning.Contracts;

public sealed record DeckDeletedEvent(Guid DeckId, Guid UserId, DeckVersion Deck, int Cards, DateTimeOffset OccurredAt) : IIntegrationEvent<DeckDeletedEvent>
{
    public static string EventType => "learning.deck-deleted";

    Guid? IIntegrationEvent.UserId => UserId;
}
