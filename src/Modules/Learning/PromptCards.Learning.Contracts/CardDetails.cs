namespace PromptCards.Learning.Contracts;

public sealed record CardDetails(
    Guid Id,
    Guid DeckId,
    string Type,
    CardFieldSet Fields,
    IReadOnlyList<string> Tags,
    string Source,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<PromptDetails> Prompts);
