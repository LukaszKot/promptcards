namespace PromptCards.Scheduling;

public sealed record PromptState(
    PromptPhase State,
    int? Step,
    DateTimeOffset? DueAt,
    int ScheduledDays,
    MemoryState? Memory,
    DateTimeOffset? LastReviewedAt,
    int Reps,
    int Lapses)
{
    public static PromptState New { get; } = new(PromptPhase.New, null, null, 0, null, null, 0, 0);
}
