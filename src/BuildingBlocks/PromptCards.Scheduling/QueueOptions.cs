namespace PromptCards.Scheduling;

public sealed record QueueOptions
{
    public required int NewPerDay { get; init; }

    public required int ReviewsPerDay { get; init; }

    public required bool NewIgnoresReviewLimit { get; init; }

    public required bool BuryNew { get; init; }

    public required bool BuryReviews { get; init; }

    public required bool BuryInterdayLearning { get; init; }

    public required QueueMix NewMix { get; init; }

    public required QueueMix InterdayLearningMix { get; init; }
}
