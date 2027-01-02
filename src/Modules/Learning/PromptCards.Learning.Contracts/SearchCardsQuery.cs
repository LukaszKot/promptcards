using Mediator;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Contracts;

public sealed record SearchCardsQuery(
    string? Query = null,
    string Mode = "cards",
    string Sort = "created",
    string Direction = "desc",
    string? Cursor = null,
    int Limit = 50,
    Guid? DeckId = null,
    IReadOnlyList<string>? Tags = null,
    string? Type = null,
    string? State = null,
    DateTimeOffset? AddedSince = null) : IQuery<Result<SearchCardsResult>>;
