using PromptCards.Learning.Contracts;

namespace PromptCards.Api.Controllers;

public sealed record UpdateCardRequest(
    Guid? DeckId = null,
    string? Type = null,
    CardFieldSet? Fields = null,
    IReadOnlyList<string>? Tags = null,
    DateTimeOffset? ExpectedUpdatedAt = null);
