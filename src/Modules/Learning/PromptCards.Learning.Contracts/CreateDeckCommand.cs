using Mediator;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Contracts;

public sealed record CreateDeckCommand(string? Name = null, Guid? PresetId = null, string? Description = null) : ICommand<Result<CreatedDeck>>;
