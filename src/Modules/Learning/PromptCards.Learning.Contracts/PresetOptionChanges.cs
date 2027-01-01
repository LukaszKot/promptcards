namespace PromptCards.Learning.Contracts;

public sealed record PresetOptionChanges(
    int? NewPerDay = null,
    int? ReviewsPerDay = null,
    bool? NewIgnoresReviewLimit = null,
    string? LearningSteps = null,
    string? RelearningSteps = null,
    double? DesiredRetention = null,
    int? MaximumInterval = null,
    int? LeechThreshold = null,
    string? LeechAction = null,
    bool? BuryNew = null,
    bool? BuryReviews = null,
    bool? BuryInterdayLearning = null,
    string? NewMix = null,
    string? InterdayLearningMix = null,
    IReadOnlyList<double>? FsrsParameters = null);
