using PromptCards.Scheduling;
using PromptCards.SharedKernel.Results;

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

    public static Result<PromptSchedule> From(PromptState state, NewPosition? newPosition)
    {
        var step = state.Step is { } index ? StepIndex.Create(index) : null;
        var scheduledDays = ScheduledDays.Create(state.ScheduledDays);
        var memory = state.Memory is { } values ? PromptMemory.Create(values.Stability, values.Difficulty) : null;
        var reps = ReviewCount.Create(state.Reps);
        var lapses = LapseCount.Create(state.Lapses);

        return Result.Combine(step ?? Result.Success(), scheduledDays, memory ?? Result.Success(), reps, lapses)
            .OnSuccess(() => new PromptSchedule
            {
                State = state.State,
                Step = step?.Value,
                DueAt = state.DueAt,
                ScheduledDays = scheduledDays.Value,
                Memory = memory?.Value,
                LastReviewedAt = state.LastReviewedAt,
                Reps = reps.Value,
                Lapses = lapses.Value,
                NewPosition = state.State == PromptPhase.New ? newPosition : null,
            });
    }

    public PromptSchedule Repeat(PromptSchedule before, PromptSchedule after) => (before.State, after.State) switch
    {
        _ when before == after => this,
        (PromptPhase.New, PromptPhase.New) => State == PromptPhase.New ? this with { NewPosition = after.NewPosition } : this,
        (_, PromptPhase.New) => after,
        _ => this with
        {
            State = after.State,
            Step = after.Step,
            DueAt = after.DueAt,
            ScheduledDays = (before.State, State) is (PromptPhase.Review, PromptPhase.Review) ? ScheduledDays : after.ScheduledDays,
            Memory = Memory ?? after.Memory,
            LastReviewedAt = LastReviewedAt ?? after.LastReviewedAt,
            NewPosition = null,
        },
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
