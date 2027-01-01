using Mediator;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Contracts;

public sealed record DeleteCardCommand(Guid Id) : ICommand<Result>;
