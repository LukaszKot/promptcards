using PromptCards.Learning.Domain.ValueObjects;

namespace PromptCards.Learning.UnitTests;

public class PromptScheduleValueTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void Step_indexes_and_counters_start_at_0(int value)
    {
        Assert.Equal(value, StepIndex.Create(value).Value.Value);
        Assert.Equal(value, ReviewCount.Create(value).Value.Value);
        Assert.Equal(value, LapseCount.Create(value).Value.Value);
    }

    [Fact]
    public void Step_indexes_and_counters_cannot_be_negative()
    {
        Assert.Equal(StepIndex.NegativeError, StepIndex.Create(-1).Error);
        Assert.Equal(ReviewCount.NegativeError, ReviewCount.Create(-1).Error);
        Assert.Equal(LapseCount.NegativeError, LapseCount.Create(-1).Error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(36500)]
    public void An_interval_up_to_the_longest_a_preset_allows_is_accepted(int value) =>
        Assert.Equal(value, ScheduledDays.Create(value).Value.Value);

    [Theory]
    [InlineData(-1)]
    [InlineData(36501)]
    public void An_interval_outside_0_to_36500_days_is_refused(int value) =>
        Assert.Equal(ScheduledDays.OutOfRangeError, ScheduledDays.Create(value).Error);
}
