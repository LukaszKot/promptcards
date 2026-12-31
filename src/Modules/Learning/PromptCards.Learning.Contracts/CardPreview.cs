namespace PromptCards.Learning.Contracts;

public sealed record CardPreview(IReadOnlyList<PromptPreview> Prompts, IReadOnlyList<int> RemovedOrdinals, Guid? DuplicateOf);
