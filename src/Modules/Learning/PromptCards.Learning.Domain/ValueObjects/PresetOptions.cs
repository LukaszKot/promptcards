using PromptCards.Scheduling;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record PresetOptions
{
    public required DailyLimit NewPerDay { get; init; }

    public required DailyLimit ReviewsPerDay { get; init; }

    public required bool NewIgnoresReviewLimit { get; init; }

    public required LearningSteps LearningSteps { get; init; }

    public required RelearningSteps RelearningSteps { get; init; }

    public required MaximumInterval MaximumInterval { get; init; }

    public required LeechThreshold LeechThreshold { get; init; }

    public required LeechAction LeechAction { get; init; }

    public required bool BuryNew { get; init; }

    public required bool BuryReviews { get; init; }

    public required bool BuryInterdayLearning { get; init; }

    public required QueueMix NewMix { get; init; }

    public required QueueMix InterdayLearningMix { get; init; }

    public static PresetOptions CreateDefault() => new()
    {
        NewPerDay = DailyLimit.Create(20).Value,
        ReviewsPerDay = DailyLimit.Create(200).Value,
        NewIgnoresReviewLimit = false,
        LearningSteps = LearningSteps.Default,
        RelearningSteps = RelearningSteps.Default,
        MaximumInterval = MaximumInterval.Default,
        LeechThreshold = LeechThreshold.Default,
        LeechAction = LeechAction.TagAndSuspend,
        BuryNew = true,
        BuryReviews = true,
        BuryInterdayLearning = true,
        NewMix = QueueMix.Mixed,
        InterdayLearningMix = QueueMix.Mixed,
    };

    public QueueOptions ToQueueOptions() => new()
    {
        NewPerDay = NewPerDay.Value,
        ReviewsPerDay = ReviewsPerDay.Value,
        NewIgnoresReviewLimit = NewIgnoresReviewLimit,
        BuryNew = BuryNew,
        BuryReviews = BuryReviews,
        BuryInterdayLearning = BuryInterdayLearning,
        NewMix = NewMix,
        InterdayLearningMix = InterdayLearningMix,
    };
}
