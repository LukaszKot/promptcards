using Mediator;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Contracts;

public sealed record DeleteDeckCommand(Guid Id) : ICommand<Result<DeletedDecks>>;
