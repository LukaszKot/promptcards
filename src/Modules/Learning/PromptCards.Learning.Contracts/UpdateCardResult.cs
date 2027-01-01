namespace PromptCards.Learning.Contracts;

public sealed record UpdateCardResult(
    DateTimeOffset UpdatedAt,
    IReadOnlyList<PromptReference> ResetPrompts,
    IReadOnlyList<PromptReference> CreatedPrompts,
    IReadOnlyList<PromptReference> RemovedPrompts);
