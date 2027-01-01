using PromptCards.Learning.Domain.Aggregates;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record CardWithPrompts(Card Card, IReadOnlyList<Prompt> Prompts);
