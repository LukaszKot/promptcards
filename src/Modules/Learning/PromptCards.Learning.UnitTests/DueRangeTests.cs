using PromptCards.Learning.Domain.ValueObjects;

namespace PromptCards.Learning.UnitTests;

public class DueRangeTests
{
    [Theory]
    [InlineData("0", 0, 0)]
    [InlineData("3", 3, 3)]
    [InlineData("1-7", 1, 7)]
    [InlineData("5-5", 5, 5)]
    [InlineData("36500", 36500, 36500)]
    public void A_number_or_a_range_of_days_is_read(string value, int first, int last)
    {
        var range = DueRange.Create(value).Value;

        Assert.Equal((first, last), (range.First, range.Last));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" 3")]
    [InlineData("-1")]
    [InlineData("+1")]
    [InlineData("3!")]
    [InlineData("1-")]
    [InlineData("7-1")]
    [InlineData("1-2-3")]
    [InlineData("36501")]
    [InlineData("99999999999")]
    [InlineData("tomorrow")]
    public void Anything_else_is_refused(string? value) => Assert.Equal(DueRange.InvalidError, DueRange.Create(value).Error);

    [Fact]
    public void Every_day_of_the_range_can_be_picked_and_no_other()
    {
        var range = DueRange.Create("1-3").Value;
        var random = new Random(232);

        Assert.Equal([1, 2, 3], Enumerable.Range(0, 200).Select(_ => range.Pick(random)).Distinct().Order());
    }
}
