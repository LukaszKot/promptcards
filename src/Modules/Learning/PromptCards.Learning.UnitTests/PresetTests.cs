using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Scheduling;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.UnitTests;

public class PresetTests
{
    private static readonly Preset Default = Preset.CreateDefault(new UserId(Guid.NewGuid()));

    [Fact]
    public void The_default_preset_is_marked_as_default() => Assert.True(Default.IsDefault);

    [Fact]
    public void The_default_preset_uses_the_default_FSRS_parameters_and_retention()
    {
        Assert.Equal(21, Default.FsrsParams.Values.Count);
        Assert.Equal(0.212, Default.FsrsParams.Values[0]);
        Assert.Equal(0.1542, Default.FsrsParams.Values[20]);
        Assert.Equal(0.9, Default.DesiredRetention.Value);
    }

    [Fact]
    public void The_default_options_match_the_spec()
    {
        var options = Default.Options;

        Assert.Equal(20, options.NewPerDay.Value);
        Assert.Equal(200, options.ReviewsPerDay.Value);
        Assert.False(options.NewIgnoresReviewLimit);
        Assert.Equal([TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(10)], options.LearningSteps.Values);
        Assert.Equal([TimeSpan.FromMinutes(10)], options.RelearningSteps.Values);
        Assert.Equal(36500, options.MaximumInterval.Value);
        Assert.Equal(8, options.LeechThreshold.Value);
        Assert.Equal(LeechAction.TagAndSuspend, options.LeechAction);
        Assert.True(options.BuryNew);
        Assert.True(options.BuryReviews);
        Assert.True(options.BuryInterdayLearning);
        Assert.Equal(QueueMix.Mixed, options.NewMix);
        Assert.Equal(QueueMix.Mixed, options.InterdayLearningMix);
    }
}
