using PromptCards.Scheduling;

namespace PromptCards.Learning.Domain;

public sealed record PresetOptions
{
    public required int NewPerDay { get; init; }

    public required int ReviewsPerDay { get; init; }

    public required bool NewIgnoresReviewLimit { get; init; }

    public required IReadOnlyList<TimeSpan> LearningSteps { get; init; }

    public required IReadOnlyList<TimeSpan> RelearningSteps { get; init; }

    public required int MaximumInterval { get; init; }

    public required int LeechThreshold { get; init; }

    public required LeechAction LeechAction { get; init; }

    public required bool BuryNew { get; init; }

    public required bool BuryReviews { get; init; }

    public required bool BuryInterdayLearning { get; init; }

    public required QueueMix NewMix { get; init; }

    public required QueueMix InterdayLearningMix { get; init; }

    public static PresetOptions CreateDefault() => new()
    {
        NewPerDay = 20,
        ReviewsPerDay = 200,
        NewIgnoresReviewLimit = false,
        LearningSteps = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(10)],
        RelearningSteps = [TimeSpan.FromMinutes(10)],
        MaximumInterval = 36500,
        LeechThreshold = 8,
        LeechAction = LeechAction.TagAndSuspend,
        BuryNew = true,
        BuryReviews = true,
        BuryInterdayLearning = true,
        NewMix = QueueMix.Mixed,
        InterdayLearningMix = QueueMix.Mixed,
    };
}
