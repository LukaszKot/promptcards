namespace PromptCards.Learning.Contracts;

public sealed record DeckVersion(Guid? ParentId, string Name, string? Description, Guid PresetId);
