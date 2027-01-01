using Mediator;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Contracts;

public sealed record UndoAnswerCommand(Guid ClientEventId) : ICommand<Result>;
