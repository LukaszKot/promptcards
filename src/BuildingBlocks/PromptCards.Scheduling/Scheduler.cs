namespace PromptCards.Scheduling;

public static class Scheduler
{
    public static AnswerResult Answer(
        PromptState state,
        Rating rating,
        DateTimeOffset answeredAt,
        SchedulingOptions options,
        StudyCalendar calendar,
        IntervalFuzz fuzz)
    {
        var today = calendar.StudyDay(answeredAt);
        var elapsedDays = state.LastReviewedAt is { } last
            ? Math.Max(today.DayNumber - calendar.StudyDay(last).DayNumber, 0)
            : 0;
        var isLapse = state.State == PromptPhase.Review && rating == Rating.Again;
        var answered = state with
        {
            Memory = MemoryAfter(rating),
            LastReviewedAt = answeredAt.ToUniversalTime(),
            Reps = state.Reps + 1,
            Lapses = state.Lapses + (isLapse ? 1 : 0),
        };

        return new(
            state.State == PromptPhase.Review && !isLapse ? ToReview(ReviewInterval()) : AnswerStep(),
            isLapse && IsLeech(answered.Lapses, options.LeechThreshold));

        PromptState AnswerStep()
        {
            var isLearning = state.State is PromptPhase.New or PromptPhase.Learning;
            var steps = isLearning ? options.LearningSteps : options.RelearningSteps;
            var step = Math.Min(state.Step ?? 0, steps.Count - 1);

            return rating switch
            {
                Rating.Easy => ToReview(Fuzz(DaysAfter(Rating.Easy), Fuzz(DaysAfter(Rating.Good), 1) + 1)),
                _ when steps.Count == 0 => ToReview(Fuzz(DaysAfter(rating), 1)),
                Rating.Again => ToStep(0, steps[0]),
                Rating.Hard => ToStep(step, HardDelay(steps, step)),
                _ when step + 1 < steps.Count => ToStep(step + 1, steps[step + 1]),
                _ => ToReview(Fuzz(DaysAfter(Rating.Good), 1)),
            };

            PromptState ToStep(int nextStep, TimeSpan delay) => answered with
            {
                State = isLearning ? PromptPhase.Learning : PromptPhase.Relearning,
                Step = nextStep,
                DueAt = DueAfter(delay),
                ScheduledDays = 0,
            };
        }

        PromptState ToReview(int days) => answered with
        {
            State = PromptPhase.Review,
            Step = null,
            DueAt = calendar.DayStart(today.AddDays(days)),
            ScheduledDays = days,
        };

        DateTimeOffset DueAfter(TimeSpan delay)
        {
            var due = answeredAt.ToUniversalTime() + delay;
            var dueDay = calendar.StudyDay(due);
            return dueDay > today ? calendar.DayStart(dueDay) : due;
        }

        int ReviewInterval()
        {
            var intervals = Fsrs6.ReviewIntervals(
                state.Memory!.Value, elapsedDays, options.DesiredRetention, options.MaximumInterval);
            var hard = Fuzz(intervals.Hard, 1);
            if (rating == Rating.Hard)
            {
                return hard;
            }

            var good = Fuzz(intervals.Good, hard + 1);
            return rating == Rating.Good ? good : Fuzz(intervals.Easy, good + 1);
        }

        int Fuzz(int interval, int minimum)
        {
            var lowest = Math.Min(minimum, options.MaximumInterval);
            return fuzz(Math.Max(interval, lowest), lowest, options.MaximumInterval);
        }

        int DaysAfter(Rating answer) =>
            Fsrs6.ScheduledDays(MemoryAfter(answer).Stability, options.DesiredRetention, options.MaximumInterval);

        MemoryState MemoryAfter(Rating answer) =>
            state.State == PromptPhase.New
                ? Fsrs6.InitialState(answer)
                : Fsrs6.NextState(state.Memory!.Value, elapsedDays, answer);
    }

    public static bool IsLeech(int lapses, int threshold) =>
        threshold > 0 && lapses >= threshold && (lapses - threshold) % ((threshold + 1) / 2) == 0;

    private static TimeSpan HardDelay(IReadOnlyList<TimeSpan> steps, int step)
    {
        if (step > 0)
        {
            return steps[step];
        }

        if (steps.Count > 1)
        {
            return (steps[0] + steps[1]) / 2;
        }

        var longer = steps[0] * 1.5;
        var cap = steps[0] + TimeSpan.FromDays(1);
        return longer < cap ? longer : cap;
    }
}
