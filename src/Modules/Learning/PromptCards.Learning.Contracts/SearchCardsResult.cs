namespace PromptCards.Learning.Contracts;

public sealed record SearchCardsResult(IReadOnlyList<FoundCard> Items, string? NextCursor);
