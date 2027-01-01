using PromptCards.Learning.Domain.ValueObjects;

namespace PromptCards.Learning.UnitTests;

public class StepListTests
{
    [Theory]
    [InlineData("30s 1m 10m 2h 1d", "30s 1m 10m 2h 1d")]
    [InlineData("  60s   90m 24h ", "1m 90m 1d")]
    [InlineData("36500d", "36500d")]
    public void Steps_are_read_and_written_as_text(string text, string expected)
    {
        Assert.Equal(expected, LearningSteps.Parse(text).Value.ToString());
        Assert.Equal(expected, RelearningSteps.Parse(text).Value.ToString());
    }

    [Theory]
    [InlineData("10")]
    [InlineData("m")]
    [InlineData("1.5h")]
    [InlineData("-1m")]
    [InlineData("1w")]
    [InlineData("1M")]
    [InlineData("1m,10m")]
    [InlineData("٣m")]
    [InlineData("99999999999999999999d")]
    public void Anything_else_is_refused(string text)
    {
        Assert.Equal(StepList.InvalidError, LearningSteps.Parse(text).Error);
        Assert.Equal(StepList.InvalidError, RelearningSteps.Parse(text).Error);
    }

    [Theory]
    [InlineData("36501d")]
    [InlineData("2147483647d")]
    public void A_step_longer_than_the_maximum_interval_is_refused(string text)
    {
        Assert.Equal(StepList.TooLongError, LearningSteps.Parse(text).Error);
        Assert.Equal(StepList.TooLongError, RelearningSteps.Parse(text).Error);
    }

    [Fact]
    public void A_zero_step_is_refused() => Assert.Equal(LearningSteps.NotPositiveError, LearningSteps.Parse("0m").Error);

    [Fact]
    public void Only_relearning_can_have_no_steps()
    {
        Assert.Equal(LearningSteps.EmptyError, LearningSteps.Parse(" ").Error);
        Assert.Equal("", RelearningSteps.Parse("").Value.ToString());
    }
}
