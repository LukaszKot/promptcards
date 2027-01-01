using Mediator;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Contracts;

public sealed record UnburyDeckCommand(Guid Id) : ICommand<Result>;
