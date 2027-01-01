using Mediator;

namespace PromptCards.Media.Contracts;

public sealed record GetMediaOwnersQuery : IQuery<IReadOnlyList<Guid>>;
