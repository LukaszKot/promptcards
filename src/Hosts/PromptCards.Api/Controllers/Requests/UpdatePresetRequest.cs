using PromptCards.Learning.Contracts;

namespace PromptCards.Api.Controllers.Requests;

public sealed record UpdatePresetRequest(string? Name = null, PresetOptionChanges? Options = null);
