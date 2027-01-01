namespace PromptCards.Learning.Contracts;

public sealed record ChangePromptsResult(IReadOnlyList<Guid> ChangedPromptIds);
