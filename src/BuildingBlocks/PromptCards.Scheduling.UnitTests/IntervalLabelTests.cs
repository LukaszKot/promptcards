namespace PromptCards.Scheduling.UnitTests;

public class IntervalLabelTests
{
    [Theory]
    [InlineData(30, "30s")]
    [InlineData(60, "1m")]
    [InlineData(330, "6m")]
    [InlineData(600, "10m")]
    [InlineData(3600, "1h")]
    [InlineData(5400, "1.5h")]
    public void Delays_within_a_day_use_seconds_minutes_and_hours(int seconds, string label) =>
        Assert.Equal(label, IntervalLabel.Of(TimeSpan.FromSeconds(seconds)));

    [Theory]
    [InlineData(1, "1d")]
    [InlineData(30, "30d")]
    [InlineData(31, "1mo")]
    [InlineData(36, "1.2mo")]
    [InlineData(364, "12mo")]
    [InlineData(365, "1y")]
    [InlineData(913, "2.5y")]
    [InlineData(36500, "100y")]
    public void Longer_intervals_use_days_months_and_years(int days, string label) =>
        Assert.Equal(label, IntervalLabel.Of(TimeSpan.FromDays(days)));
}
