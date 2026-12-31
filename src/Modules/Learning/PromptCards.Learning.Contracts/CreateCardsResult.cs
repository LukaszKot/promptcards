namespace PromptCards.Learning.Contracts;

public sealed record CreateCardsResult(IReadOnlyList<CreateCardResult> Results);
