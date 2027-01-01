namespace PromptCards.Learning.Contracts;

public sealed record NewCard(Guid DeckId, string? Type, CardFieldSet? Fields, IReadOnlyList<string>? Tags = null);
