using Mediator;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Contracts;

public sealed record CreateCardsCommand(IReadOnlyList<NewCard> Cards) : ICommand<Result<CreateCardsResult>>;
