using Mediator;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Media.Contracts;

public sealed record GetMediaUrlQuery(Guid Id) : IQuery<Result<Uri>>;
