namespace PromptCards.Learning.Contracts;

public sealed record PresetDetails(Guid Id, string Name, bool IsDefault, PresetOptionValues Options);
