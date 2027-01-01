namespace PromptCards.Learning.Contracts;

public sealed record PresetOptionValues(
    int NewPerDay,
    int ReviewsPerDay,
    bool NewIgnoresReviewLimit,
    string LearningSteps,
    string RelearningSteps,
    double DesiredRetention,
    int MaximumInterval,
    int LeechThreshold,
    string LeechAction,
    bool BuryNew,
    bool BuryReviews,
    bool BuryInterdayLearning,
    string NewMix,
    string InterdayLearningMix,
    IReadOnlyList<double> FsrsParameters);
