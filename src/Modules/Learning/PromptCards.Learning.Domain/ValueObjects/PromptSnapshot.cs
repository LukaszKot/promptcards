namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record PromptSnapshot
{
    public required PromptSchedule Schedule { get; init; }

    public required PromptOverrides Overrides { get; init; }
}
