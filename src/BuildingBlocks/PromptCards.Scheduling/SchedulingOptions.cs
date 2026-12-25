namespace PromptCards.Scheduling;

public sealed record SchedulingOptions
{
    public required IReadOnlyList<TimeSpan> LearningSteps
    {
        get;
        init => field = value.Count > 0
            ? value
            : throw new ArgumentException("At least one learning step is required.", nameof(LearningSteps));
    }

    public required IReadOnlyList<TimeSpan> RelearningSteps { get; init; }

    public required double DesiredRetention { get; init; }

    public required int MaximumInterval { get; init; }

    public required int LeechThreshold { get; init; }
}
