namespace PromptCards.Learning.Contracts;

public sealed record CardVersion(Guid DeckId, string Type, CardFieldSet Fields, IReadOnlyList<string> Tags);
