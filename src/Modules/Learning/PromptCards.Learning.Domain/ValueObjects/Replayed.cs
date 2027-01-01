namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record Replayed(PromptSnapshot State, bool IsNewLeech);
