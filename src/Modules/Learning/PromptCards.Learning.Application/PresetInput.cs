using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Scheduling;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Application;

internal static class PresetInput
{
    public static readonly Error UnknownLeechActionError = new(
        "preset.unknown-leech-action", $"The leech action must be one of: {WireName.List<LeechAction>()}.");

    public static readonly Error UnknownMixError = new("preset.unknown-mix", $"A mix must be one of: {WireName.List<QueueMix>()}.");

    public static Result<Preset> Apply(this Preset preset, PresetName name, PresetOptionChanges? sent)
    {
        var changes = sent ?? new PresetOptionChanges();
        var current = preset.Options;
        var newPerDay = changes.NewPerDay is { } news ? DailyLimit.Create(news) : current.NewPerDay;
        var reviewsPerDay = changes.ReviewsPerDay is { } reviews ? DailyLimit.Create(reviews) : current.ReviewsPerDay;
        var learningSteps = changes.LearningSteps is { } learning ? LearningSteps.Parse(learning) : current.LearningSteps;
        var relearningSteps = changes.RelearningSteps is { } relearning ? RelearningSteps.Parse(relearning) : current.RelearningSteps;
        var retention = changes.DesiredRetention is { } desired ? DesiredRetention.Create(desired) : preset.DesiredRetention;
        var maximumInterval = changes.MaximumInterval is { } days ? MaximumInterval.Create(days) : current.MaximumInterval;
        var leechThreshold = changes.LeechThreshold is { } lapses ? LeechThreshold.Create(lapses) : current.LeechThreshold;
        var leechAction = Parse(changes.LeechAction, current.LeechAction, UnknownLeechActionError);
        var newMix = Parse(changes.NewMix, current.NewMix, UnknownMixError);
        var interdayLearningMix = Parse(changes.InterdayLearningMix, current.InterdayLearningMix, UnknownMixError);
        var fsrsParameters = changes.FsrsParameters is { } parameters ? FsrsParameters.Create(parameters) : preset.FsrsParams;

        return Result
            .Combine(
                newPerDay,
                reviewsPerDay,
                learningSteps,
                relearningSteps,
                retention,
                maximumInterval,
                leechThreshold,
                leechAction,
                newMix,
                interdayLearningMix,
                fsrsParameters)
            .OnSuccess(() =>
            {
                var options = new PresetOptions
                {
                    NewPerDay = newPerDay.Value,
                    ReviewsPerDay = reviewsPerDay.Value,
                    NewIgnoresReviewLimit = changes.NewIgnoresReviewLimit ?? current.NewIgnoresReviewLimit,
                    LearningSteps = learningSteps.Value,
                    RelearningSteps = relearningSteps.Value,
                    MaximumInterval = maximumInterval.Value,
                    LeechThreshold = leechThreshold.Value,
                    LeechAction = leechAction.Value,
                    BuryNew = changes.BuryNew ?? current.BuryNew,
                    BuryReviews = changes.BuryReviews ?? current.BuryReviews,
                    BuryInterdayLearning = changes.BuryInterdayLearning ?? current.BuryInterdayLearning,
                    NewMix = newMix.Value,
                    InterdayLearningMix = interdayLearningMix.Value,
                };
                preset.Change(name, options, fsrsParameters.Value, retention.Value);

                return preset;
            });
    }

    private static Result<T> Parse<T>(string? name, T current, Error unknownError)
        where T : struct, Enum =>
        name is null ? current
        : WireName.Parse<T>(name) is { } known ? known
        : unknownError;
}
