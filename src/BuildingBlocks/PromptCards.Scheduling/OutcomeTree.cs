namespace PromptCards.Scheduling;

public static class OutcomeTree
{
    public const int Depth = 3;

    public static OutcomeSet Build(
        Guid promptId,
        PromptState state,
        DateTimeOffset answeredAt,
        SchedulingOptions options,
        StudyCalendar calendar,
        DueLoad load)
    {
        return BuildLevel(state, answeredAt, Depth);

        OutcomeSet BuildLevel(PromptState before, DateTimeOffset at, int depth)
        {
            var today = calendar.StudyDay(at);
            var fuzz = DeterministicFuzz.ForPrompt(promptId, before.Reps, load);

            return new(After(Rating.Again), After(Rating.Hard), After(Rating.Good), After(Rating.Easy));

            Outcome After(Rating rating)
            {
                var after = Scheduler.Answer(before, rating, at, options, calendar, fuzz).State;
                var dueAt = after.DueAt!.Value;
                var dueDay = calendar.StudyDay(dueAt);
                if (after.State == PromptPhase.Review || dueDay > today)
                {
                    var interval = TimeSpan.FromDays(dueDay.DayNumber - today.DayNumber);
                    return new(after, IntervalLabel.Of(interval), null, dueDay, null);
                }

                var delay = dueAt - at;
                return new(after, IntervalLabel.Of(delay), delay, null, depth > 1 ? BuildLevel(after, dueAt, depth - 1) : null);
            }
        }
    }
}
