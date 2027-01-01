using Mediator;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Contracts;

public sealed record GetCardQuery(Guid Id) : IQuery<Result<CardDetails>>;
