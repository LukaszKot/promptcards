using Mediator;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Contracts;

public sealed record UpdatePresetCommand(Guid Id, string? Name = null, PresetOptionChanges? Options = null) : ICommand<Result>;
