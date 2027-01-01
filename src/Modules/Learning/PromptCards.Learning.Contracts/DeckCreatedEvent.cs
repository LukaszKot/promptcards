using PromptCards.SharedKernel.Messaging;

namespace PromptCards.Learning.Contracts;

public sealed record DeckCreatedEvent(Guid DeckId, Guid UserId, DeckVersion Deck, DateTimeOffset OccurredAt) : IIntegrationEvent<DeckCreatedEvent>
{
    public static string EventType => "learning.deck-created";

    Guid? IIntegrationEvent.UserId => UserId;
}
