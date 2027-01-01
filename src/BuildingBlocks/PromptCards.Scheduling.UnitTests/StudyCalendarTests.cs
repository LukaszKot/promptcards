using System.Globalization;

namespace PromptCards.Scheduling.UnitTests;

public class StudyCalendarTests
{
    [Theory]
    [InlineData(PromptPhase.Learning, "2026-06-10T02:00:00Z", true)]
    [InlineData(PromptPhase.Relearning, "2026-06-10T02:00:00Z", true)]
    [InlineData(PromptPhase.Learning, "2026-06-10T01:59:59Z", false)]
    [InlineData(PromptPhase.Review, "2026-06-12T02:00:00Z", false)]
    public void Learning_that_crosses_the_day_start_is_interday(PromptPhase phase, string dueAt, bool expected)
    {
        var state = new PromptState(phase, 0, Instant(dueAt), 0, null, Instant("2026-06-09T20:00:00Z"), 1, 0);

        Assert.Equal(expected, Calendar("Europe/Warsaw", 4).IsInterdayLearning(state));
    }

    [Fact]
    public void A_new_prompt_is_not_interday_learning() =>
        Assert.False(Calendar("Europe/Warsaw", 4).IsInterdayLearning(PromptState.New));

    [Theory]
    [InlineData("Europe/Warsaw", 4, "2026-06-10T01:59:59Z", "2026-06-09")]
    [InlineData("Europe/Warsaw", 4, "2026-06-10T02:00:00Z", "2026-06-10")]
    [InlineData("America/New_York", 4, "2026-06-10T07:59:59Z", "2026-06-09")]
    [InlineData("America/New_York", 4, "2026-06-10T08:00:00Z", "2026-06-10")]
    [InlineData("Europe/Warsaw", 0, "2026-06-09T21:59:59Z", "2026-06-09")]
    [InlineData("Europe/Warsaw", 0, "2026-06-09T22:00:00Z", "2026-06-10")]
    public void Study_day_starts_at_the_local_day_start_hour(string zone, int hour, string instant, string expected) =>
        Assert.Equal(Day(expected), Calendar(zone, hour).StudyDay(Instant(instant)));

    [Theory]
    [InlineData("Europe/Warsaw", 4, "2026-03-28", "2026-03-28T03:00:00Z")]
    [InlineData("Europe/Warsaw", 4, "2026-03-29", "2026-03-29T02:00:00Z")]
    [InlineData("Europe/Warsaw", 4, "2026-10-24", "2026-10-24T02:00:00Z")]
    [InlineData("Europe/Warsaw", 4, "2026-10-25", "2026-10-25T03:00:00Z")]
    [InlineData("Europe/Warsaw", 2, "2026-03-29", "2026-03-29T01:00:00Z")]
    [InlineData("Europe/Warsaw", 2, "2026-10-25", "2026-10-25T00:00:00Z")]
    [InlineData("Europe/Dublin", 1, "2026-03-29", "2026-03-29T01:00:00Z")]
    [InlineData("Europe/Dublin", 1, "2026-10-25", "2026-10-25T00:00:00Z")]
    [InlineData("America/New_York", 2, "2026-03-08", "2026-03-08T07:00:00Z")]
    [InlineData("America/New_York", 1, "2026-11-01", "2026-11-01T05:00:00Z")]
    public void Day_start_handles_clock_changes(string zone, int hour, string day, string expected)
    {
        var start = Calendar(zone, hour).DayStart(Day(day));

        Assert.Equal(Instant(expected), start);
        Assert.Equal(TimeSpan.Zero, start.Offset);
    }

    [Theory]
    [InlineData("Europe/Warsaw", 4)]
    [InlineData("Europe/Warsaw", 2)]
    [InlineData("Europe/Warsaw", 0)]
    [InlineData("Europe/Dublin", 1)]
    [InlineData("America/New_York", 2)]
    [InlineData("America/New_York", 1)]
    [InlineData("Asia/Kolkata", 4)]
    public void Each_study_day_begins_exactly_at_its_day_start(string zone, int hour)
    {
        var calendar = Calendar(zone, hour);

        foreach (var day in Enumerable.Range(0, 365).Select(new DateOnly(2026, 1, 1).AddDays))
        {
            var start = calendar.DayStart(day);

            Assert.Equal(day, calendar.StudyDay(start));
            Assert.Equal(day.AddDays(-1), calendar.StudyDay(start.AddTicks(-1)));
        }
    }

    [Theory]
    [InlineData("2026-03-28T20:00:00Z", "2026-03-30T02:00:00Z", 2)]
    [InlineData("2026-10-24T20:00:00Z", "2026-10-26T03:00:00Z", 2)]
    [InlineData("2026-03-28T03:00:00Z", "2026-03-29T02:00:00Z", 1)]
    [InlineData("2026-10-24T02:00:00Z", "2026-10-25T02:59:59Z", 0)]
    [InlineData("2026-10-24T02:00:00Z", "2026-10-25T03:00:00Z", 1)]
    public void Elapsed_days_are_whole_across_clock_changes(string from, string to, int expected)
    {
        var calendar = Calendar("Europe/Warsaw", 4);

        Assert.Equal(
            expected,
            calendar.StudyDay(Instant(to)).DayNumber - calendar.StudyDay(Instant(from)).DayNumber);
    }

    [Fact]
    public void Day_start_hour_defaults_to_4() => Assert.Equal(4, new StudyCalendar(TimeZoneInfo.Utc).DayStartHour);

    private static StudyCalendar Calendar(string zone, int hour) =>
        new(TimeZoneInfo.FindSystemTimeZoneById(zone), hour);

    private static DateOnly Day(string value) => DateOnly.Parse(value, CultureInfo.InvariantCulture);

    private static DateTimeOffset Instant(string value) => DateTimeOffset.Parse(value, CultureInfo.InvariantCulture);
}
