namespace PromptCards.Learning.Contracts;

public sealed record FoundCard(
    Guid Id,
    Guid DeckId,
    string Type,
    CardFieldSet Fields,
    IReadOnlyList<string> Tags,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<FoundPrompt> Prompts);
