namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record CardSnapshot(DeckId DeckId, CardType Type, CardFields Fields, IReadOnlyList<Tag> Tags);
