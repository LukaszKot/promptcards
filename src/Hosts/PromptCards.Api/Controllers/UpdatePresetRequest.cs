using PromptCards.Learning.Contracts;

namespace PromptCards.Api.Controllers;

public sealed record UpdatePresetRequest(string? Name = null, PresetOptionChanges? Options = null);
