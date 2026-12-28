using PromptCards.Scheduling;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record PromptSchedule
{
    private PromptSchedule()
    {
    }

    public PromptPhase State { get; private init; }

    public int? Step { get; private init; }

    public DateTimeOffset? DueAt { get; private init; }

    public int ScheduledDays { get; private init; }

    public PromptMemory? Memory { get; private init; }

    public DateTimeOffset? LastReviewedAt { get; private init; }

    public int Reps { get; private init; }

    public int Lapses { get; private init; }

    public int? NewPosition { get; private init; }

    public static PromptSchedule From(PromptState state, int? newPosition) => new()
    {
        State = state.State,
        Step = state.Step,
        DueAt = state.DueAt,
        ScheduledDays = state.ScheduledDays,
        Memory = state.Memory is { } memory ? PromptMemory.Create(memory.Stability, memory.Difficulty).Value : null,
        LastReviewedAt = state.LastReviewedAt,
        Reps = state.Reps,
        Lapses = state.Lapses,
        NewPosition = state.State == PromptPhase.New ? newPosition : null,
    };

    public PromptState ToPromptState() => new(
        State,
        Step,
        DueAt,
        ScheduledDays,
        Memory is null ? null : new MemoryState(Memory.Stability, Memory.Difficulty),
        LastReviewedAt,
        Reps,
        Lapses);
}
