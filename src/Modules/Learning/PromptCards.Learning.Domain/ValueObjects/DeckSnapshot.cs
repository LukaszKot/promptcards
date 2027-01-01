namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record DeckSnapshot(DeckId? ParentId, DeckName Name, string? Description, PresetId PresetId);
