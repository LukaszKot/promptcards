namespace PromptCards.Learning.Contracts;

public sealed record DeckDetails(
    Guid Id,
    Guid? ParentId,
    string Name,
    string? Description,
    Guid PresetId,
    string PresetName,
    bool IsDefault,
    DeckCounts Counts);
