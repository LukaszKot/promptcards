using PromptCards.Learning.Application;
using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.Events;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Learning.Infrastructure.Persistence;
using PromptCards.Messaging.Outbox;
using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Messaging;

namespace PromptCards.Learning.Infrastructure;

internal sealed class LearningEventMapper : IIntegrationEventMapper<LearningDbContext>
{
    public IEnumerable<IIntegrationEvent> Map(IDomainEvent domainEvent) => domainEvent switch
    {
        CardCreated created => [new CardCreatedEvent(created.CardId.Value, created.UserId.Value, ToVersion(created.Card), created.OccurredAt)],
        CardUpdated updated =>
        [
            new CardUpdatedEvent(
                updated.CardId.Value, updated.UserId.Value, ToVersion(updated.Before), ToVersion(updated.After), updated.OccurredAt),
        ],
        CardDeleted deleted => [new CardDeletedEvent(deleted.CardId.Value, deleted.UserId.Value, ToVersion(deleted.Card), deleted.OccurredAt)],
        DeckCreated created => [new DeckCreatedEvent(created.DeckId.Value, created.UserId.Value, ToVersion(created.Deck), created.OccurredAt)],
        DeckUpdated updated =>
        [
            new DeckUpdatedEvent(
                updated.DeckId.Value, updated.UserId.Value, ToVersion(updated.Before), ToVersion(updated.After), updated.OccurredAt),
        ],
        DeckDeleted deleted =>
        [
            new DeckDeletedEvent(deleted.DeckId.Value, deleted.UserId.Value, ToVersion(deleted.Deck), deleted.Cards, deleted.OccurredAt),
        ],
        _ => [],
    };

    private static DeckVersion ToVersion(DeckSnapshot deck) =>
        new(deck.ParentId?.Value, deck.Name.Value, deck.Description, deck.PresetId.Value);

    private static CardVersion ToVersion(CardSnapshot card) => new(
        card.DeckId.Value,
        WireName.Of(card.Type),
        new CardFieldSet(card.Fields.Front, card.Fields.Back, card.Fields.Text, card.Fields.Extra, card.Fields.AddReverse),
        [.. card.Tags.Select(tag => tag.Value)]);
}
