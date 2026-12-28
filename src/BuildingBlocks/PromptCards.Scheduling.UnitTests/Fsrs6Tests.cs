namespace PromptCards.Scheduling.UnitTests;

public class Fsrs6Tests
{
    [Theory]
    [InlineData(1)]
    [InlineData(30)]
    [InlineData(36500)]
    public void Retrievability_is_90_percent_after_stability_days(int days) =>
        Assert.Equal(0.9, Fsrs6.Retrievability(days, days), 10);

    [Fact]
    public void Retrievability_is_1_on_the_day_of_the_answer() => Assert.Equal(1, Fsrs6.Retrievability(0, 5));

    [Theory]
    [InlineData(0.212)]
    [InlineData(30)]
    [InlineData(36500)]
    public void Interval_equals_stability_at_90_percent_retention(double stability) =>
        Assert.Equal(stability, Fsrs6.Interval(0.9, stability), 6);

    [Fact]
    public void Review_intervals_are_strictly_ordered_below_the_maximum() =>
        Assert.Equal(
            new ReviewIntervals(1, 2, 3),
            Fsrs6.ReviewIntervals(new MemoryState(0.001, 5), 1, 0.9, 36500));

    [Theory]
    [InlineData(100)]
    [InlineData(1)]
    public void Review_intervals_tie_at_the_maximum(int maximum) =>
        Assert.Equal(
            new ReviewIntervals(maximum, maximum, maximum),
            Fsrs6.ReviewIntervals(new MemoryState(100, 5), 100, 0.9, maximum));

    [Theory]
    [InlineData(Rating.Hard)]
    [InlineData(Rating.Good)]
    [InlineData(Rating.Easy)]
    public void Same_day_pass_never_lowers_stability(Rating rating)
    {
        foreach (var stability in new[] { 0.001, 1, 50, 36500 })
        {
            Assert.True(Fsrs6.NextState(new MemoryState(stability, 5), 0, rating).Stability >= stability);
        }
    }
}
