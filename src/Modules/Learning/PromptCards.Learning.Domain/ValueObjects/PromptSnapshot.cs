namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record PromptSnapshot
{
    public required PromptSchedule Schedule { get; init; }

    public required PromptOverrides Overrides { get; init; }

    public PromptSnapshot Repeat(PromptSnapshot before, PromptSnapshot after) => new()
    {
        Schedule = Schedule.Repeat(before.Schedule, after.Schedule),
        Overrides = Overrides.Repeat(before.Overrides, after.Overrides),
    };
}
