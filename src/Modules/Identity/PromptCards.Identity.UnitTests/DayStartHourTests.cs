using PromptCards.Identity.Domain.ValueObjects;

namespace PromptCards.Identity.UnitTests;

public class DayStartHourTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(23)]
    public void An_hour_of_the_day_is_accepted(int hour) =>
        Assert.Equal(hour, DayStartHour.Create(hour).Value.Value);

    [Theory]
    [InlineData(-1)]
    [InlineData(24)]
    public void Anything_else_is_refused(int hour)
    {
        var dayStartHour = DayStartHour.Create(hour);

        Assert.True(dayStartHour.IsFailure);
        Assert.Equal(DayStartHour.OutOfRangeError, dayStartHour.Error);
    }

    [Fact]
    public void The_default_is_4() => Assert.Equal(4, DayStartHour.Default.Value);
}
