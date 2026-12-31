using Mediator;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Contracts;

public sealed record PreviewCardQuery(string? Type, CardFieldSet? Fields, Guid? CardId = null) : IQuery<Result<CardPreview>>;
