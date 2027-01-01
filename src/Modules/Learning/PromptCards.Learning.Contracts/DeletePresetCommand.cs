using Mediator;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Contracts;

public sealed record DeletePresetCommand(Guid Id) : ICommand<Result>;
