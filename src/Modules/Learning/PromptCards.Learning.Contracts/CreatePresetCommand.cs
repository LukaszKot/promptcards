using Mediator;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Contracts;

public sealed record CreatePresetCommand(string? Name = null, PresetOptionChanges? Options = null) : ICommand<Result<CreatedPreset>>;
