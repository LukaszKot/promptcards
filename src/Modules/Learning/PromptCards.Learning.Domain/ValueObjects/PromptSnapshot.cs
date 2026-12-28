using PromptCards.Scheduling;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record PromptSnapshot
{
    public required PromptPhase State { get; init; }

    public required int? Step { get; init; }

    public required DateTimeOffset? DueAt { get; init; }

    public required int ScheduledDays { get; init; }

    public required double? Stability { get; init; }

    public required double? Difficulty { get; init; }

    public required DateTimeOffset? LastReviewedAt { get; init; }

    public required int Reps { get; init; }

    public required int Lapses { get; init; }

    public required int? NewPosition { get; init; }

    public required bool Suspended { get; init; }

    public required DateTimeOffset? BuriedUntil { get; init; }

    public required int Flag { get; init; }
}
