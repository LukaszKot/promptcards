using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Scheduling;

namespace PromptCards.Learning.UnitTests;

public class PresetValueTests
{
    private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);

    public static TheoryData<TimeSpan> NotLongerThanZero => [TimeSpan.Zero, -Minute];

    [Theory]
    [InlineData(0)]
    [InlineData(9999)]
    public void A_daily_limit_of_0_or_more_is_accepted(int value) => Assert.Equal(value, DailyLimit.Create(value).Value.Value);

    [Fact]
    public void A_negative_daily_limit_is_refused() => Assert.Equal(DailyLimit.NegativeError, DailyLimit.Create(-1).Error);

    [Theory]
    [InlineData(1)]
    [InlineData(36500)]
    public void A_maximum_interval_within_the_range_is_accepted(int value) =>
        Assert.Equal(value, MaximumInterval.Create(value).Value.Value);

    [Theory]
    [InlineData(0)]
    [InlineData(36501)]
    public void A_maximum_interval_outside_the_range_is_refused(int value) =>
        Assert.Equal(MaximumInterval.OutOfRangeError, MaximumInterval.Create(value).Error);

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public void A_leech_threshold_of_0_or_more_is_accepted(int value) =>
        Assert.Equal(value, LeechThreshold.Create(value).Value.Value);

    [Fact]
    public void A_negative_leech_threshold_is_refused() =>
        Assert.Equal(LeechThreshold.NegativeError, LeechThreshold.Create(-1).Error);

    [Theory]
    [InlineData(0.7)]
    [InlineData(0.97)]
    public void A_desired_retention_within_the_range_is_accepted(double value) =>
        Assert.Equal(value, DesiredRetention.Create(value).Value.Value);

    [Theory]
    [InlineData(0.69)]
    [InlineData(0.98)]
    [InlineData(double.NaN)]
    public void A_desired_retention_outside_the_range_is_refused(double value) =>
        Assert.Equal(DesiredRetention.OutOfRangeError, DesiredRetention.Create(value).Error);

    [Fact]
    public void Learning_needs_at_least_one_step()
    {
        Assert.Equal([Minute], LearningSteps.Create([Minute]).Value.Values);
        Assert.Equal(LearningSteps.EmptyError, LearningSteps.Create([]).Error);
    }

    [Fact]
    public void Relearning_can_have_no_steps() => Assert.Empty(RelearningSteps.Create([]).Value.Values);

    [Theory]
    [MemberData(nameof(NotLongerThanZero))]
    public void A_step_that_is_not_longer_than_zero_is_refused(TimeSpan step)
    {
        Assert.Equal(LearningSteps.NotPositiveError, LearningSteps.Create([Minute, step]).Error);
        Assert.Equal(RelearningSteps.NotPositiveError, RelearningSteps.Create([Minute, step]).Error);
    }

    [Theory]
    [InlineData(20)]
    [InlineData(22)]
    public void FSRS_parameters_that_are_not_21_numbers_are_refused(int count) =>
        Assert.Equal(FsrsParameters.InvalidError, FsrsParameters.Create(new double[count]).Error);

    [Fact]
    public void FSRS_parameters_must_be_finite() =>
        Assert.Equal(FsrsParameters.InvalidError, FsrsParameters.Create([.. Fsrs6.DefaultParameters.Take(20), double.NaN]).Error);

    [Fact]
    public void Lists_with_the_same_values_are_equal()
    {
        Assert.Equal(LearningSteps.Create([Minute]).Value, LearningSteps.Create([Minute]).Value);
        Assert.Equal(RelearningSteps.Create([Minute]).Value, RelearningSteps.Create([Minute]).Value);
        Assert.Equal(FsrsParameters.Default, FsrsParameters.Create([.. Fsrs6.DefaultParameters]).Value);
    }

    [Fact]
    public void A_list_does_not_change_with_the_one_it_was_created_from()
    {
        List<TimeSpan> source = [Minute];
        var steps = LearningSteps.Create(source).Value;

        source.Clear();

        Assert.Equal([Minute], steps.Values);
    }
}
