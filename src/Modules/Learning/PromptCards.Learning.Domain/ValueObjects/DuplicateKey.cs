namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record DuplicateKey(CardType Type, FirstFieldHash Hash);
