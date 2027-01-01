using Mediator;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Contracts;

public sealed record UpdateCardCommand(
    Guid Id,
    Guid? DeckId = null,
    string? Type = null,
    CardFieldSet? Fields = null,
    IReadOnlyList<string>? Tags = null,
    DateTimeOffset? ExpectedUpdatedAt = null) : ICommand<Result<UpdateCardResult>>;
