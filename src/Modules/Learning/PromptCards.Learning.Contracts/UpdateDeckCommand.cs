using Mediator;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Contracts;

public sealed record UpdateDeckCommand(
    Guid Id,
    string? Name = null,
    DeckParent? Parent = null,
    Guid? PresetId = null,
    string? Description = null) : ICommand<Result>;
