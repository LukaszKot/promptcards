namespace PromptCards.Scheduling;

public sealed record StudyCalendar(TimeZoneInfo TimeZone, int DayStartHour = 4)
{
    public DateOnly StudyDay(DateTimeOffset instant) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, TimeZone).DateTime.AddHours(-DayStartHour));

    public bool IsInterdayLearning(PromptState state) =>
        state.State is PromptPhase.Learning or PromptPhase.Relearning
        && StudyDay(state.DueAt!.Value) > StudyDay(state.LastReviewedAt!.Value);

    public DateTimeOffset DayStart(DateOnly day)
    {
        var local = day.ToDateTime(new TimeOnly(DayStartHour, 0));
        var isAtClockChange = TimeZone.IsInvalidTime(local) || TimeZone.IsAmbiguousTime(local);
        var offset = TimeZone.GetUtcOffset(isAtClockChange ? local.AddDays(-1) : local);

        return new DateTimeOffset(local, offset).ToUniversalTime();
    }
}
