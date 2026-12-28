using PromptCards.Scheduling;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record PromptSchedule
{
    private PromptSchedule()
    {
    }

    public PromptPhase State { get; private init; }

    public StepIndex? Step { get; private init; }

    public DateTimeOffset? DueAt { get; private init; }

    public ScheduledDays ScheduledDays { get; private init; } = null!;

    public PromptMemory? Memory { get; private init; }

    public DateTimeOffset? LastReviewedAt { get; private init; }

    public ReviewCount Reps { get; private init; } = null!;

    public LapseCount Lapses { get; private init; } = null!;

    public NewPosition? NewPosition { get; private init; }

    public static PromptSchedule From(PromptState state, NewPosition? newPosition) => new()
    {
        State = state.State,
        Step = state.Step is { } step ? StepIndex.Create(step).Value : null,
        DueAt = state.DueAt,
        ScheduledDays = ScheduledDays.Create(state.ScheduledDays).Value,
        Memory = state.Memory is { } memory ? PromptMemory.Create(memory.Stability, memory.Difficulty).Value : null,
        LastReviewedAt = state.LastReviewedAt,
        Reps = ReviewCount.Create(state.Reps).Value,
        Lapses = LapseCount.Create(state.Lapses).Value,
        NewPosition = state.State == PromptPhase.New ? newPosition : null,
    };

    public PromptState ToPromptState() => new(
        State,
        Step?.Value,
        DueAt,
        ScheduledDays.Value,
        Memory is null ? null : new MemoryState(Memory.Stability, Memory.Difficulty),
        LastReviewedAt,
        Reps.Value,
        Lapses.Value);
}
