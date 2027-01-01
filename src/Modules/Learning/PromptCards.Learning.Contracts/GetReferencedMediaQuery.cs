using Mediator;

namespace PromptCards.Learning.Contracts;

public sealed record GetReferencedMediaQuery : IQuery<IReadOnlySet<Guid>>;
