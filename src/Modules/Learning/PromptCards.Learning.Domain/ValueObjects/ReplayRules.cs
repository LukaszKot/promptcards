using PromptCards.Scheduling;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record ReplayRules(
    SchedulingOptions Options, LeechAction LeechAction, StudyCalendar Calendar, Func<DateOnly, DueLoad> LoadOn)
{
    public Result<Replayed> Answer(PromptId promptId, PromptSnapshot before, Rating rating, DateTimeOffset answeredAt)
    {
        var state = before.Schedule.ToPromptState();
        var fuzz = DeterministicFuzz.ForPrompt(promptId.Value, state.Reps, LoadOn(Calendar.StudyDay(answeredAt)));
        var answered = Scheduler.Answer(state, rating, answeredAt, Options, Calendar, fuzz);
        var suspends = answered.IsLeech && LeechAction == LeechAction.TagAndSuspend;

        return PromptSchedule.From(answered.State, null).OnSuccess(schedule => new Replayed(
            new PromptSnapshot { Schedule = schedule, Overrides = suspends ? before.Overrides with { Suspended = true } : before.Overrides },
            answered.IsLeech));
    }

    public bool WasLeech(PromptSnapshot before, PromptSnapshot after) =>
        after.Schedule.Lapses.Value > before.Schedule.Lapses.Value
        && Scheduler.IsLeech(after.Schedule.Lapses.Value, Options.LeechThreshold);
}
