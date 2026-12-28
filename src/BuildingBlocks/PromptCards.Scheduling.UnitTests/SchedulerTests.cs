namespace PromptCards.Scheduling.UnitTests;

public class SchedulerTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly StudyCalendar Calendar = new(TimeZoneInfo.Utc);
    private static readonly MemoryState Memory = new(10, 5);

    private static readonly SchedulingOptions Options = new()
    {
        LearningSteps = Minutes(1, 10),
        RelearningSteps = Minutes(10),
        DesiredRetention = 0.9,
        MaximumInterval = 36500,
        LeechThreshold = 8,
    };

    [Theory]
    [InlineData(Rating.Again, 0, 60)]
    [InlineData(Rating.Hard, 0, 330)]
    [InlineData(Rating.Good, 1, 600)]
    public void New_prompt_enters_learning(Rating rating, int step, int delaySeconds)
    {
        var next = Answer(PromptState.New, rating).State;

        Assert.Equal(
            new PromptState(
                PromptPhase.Learning, step, Now.AddSeconds(delaySeconds), 0, Fsrs6.InitialState(rating), Now, 1, 0),
            next);
    }

    [Fact]
    public void New_prompt_answered_easy_graduates_at_once() =>
        Assert.Equal(
            new PromptState(
                PromptPhase.Review, null, DayStartIn(8), 8, Fsrs6.InitialState(Rating.Easy), Now, 1, 0),
            Answer(PromptState.New, Rating.Easy).State);

    [Fact]
    public void Two_good_answers_with_default_steps_graduate_to_two_days()
    {
        var learning = Answer(PromptState.New, Rating.Good).State;
        var graduated = Answer(learning, Rating.Good, learning.DueAt).State;

        AssertReview(graduated, 2);
        Assert.Equal(2, graduated.Reps);
    }

    [Theory]
    [InlineData(PromptPhase.Learning, 0, Rating.Again, 0, 1)]
    [InlineData(PromptPhase.Learning, 0, Rating.Hard, 0, 5.5)]
    [InlineData(PromptPhase.Learning, 0, Rating.Good, 1, 10)]
    [InlineData(PromptPhase.Learning, 1, Rating.Again, 0, 1)]
    [InlineData(PromptPhase.Learning, 1, Rating.Hard, 1, 10)]
    [InlineData(PromptPhase.Learning, 1, Rating.Good, 2, 30)]
    [InlineData(PromptPhase.Learning, 2, Rating.Again, 0, 1)]
    [InlineData(PromptPhase.Learning, 2, Rating.Hard, 2, 30)]
    [InlineData(PromptPhase.Relearning, 0, Rating.Again, 0, 1)]
    [InlineData(PromptPhase.Relearning, 0, Rating.Hard, 0, 5.5)]
    [InlineData(PromptPhase.Relearning, 0, Rating.Good, 1, 10)]
    [InlineData(PromptPhase.Relearning, 1, Rating.Again, 0, 1)]
    [InlineData(PromptPhase.Relearning, 1, Rating.Hard, 1, 10)]
    [InlineData(PromptPhase.Relearning, 1, Rating.Good, 2, 30)]
    [InlineData(PromptPhase.Relearning, 2, Rating.Again, 0, 1)]
    [InlineData(PromptPhase.Relearning, 2, Rating.Hard, 2, 30)]
    public void Answer_moves_between_steps(
        PromptPhase phase, int step, Rating rating, int expectedStep, double expectedMinutes)
    {
        var next = Answer(InStep(phase, step), rating, options: WithSteps(phase, Minutes(1, 10, 30))).State;

        Assert.Equal(phase, next.State);
        Assert.Equal(expectedStep, next.Step);
        Assert.Equal(Now.AddMinutes(expectedMinutes), next.DueAt);
        Assert.Equal(0, next.ScheduledDays);
        Assert.Equal(3, next.Lapses);
    }

    [Theory]
    [InlineData(PromptPhase.Learning, 2, Rating.Good)]
    [InlineData(PromptPhase.Learning, 0, Rating.Easy)]
    [InlineData(PromptPhase.Learning, 1, Rating.Easy)]
    [InlineData(PromptPhase.Learning, 2, Rating.Easy)]
    [InlineData(PromptPhase.Relearning, 2, Rating.Good)]
    [InlineData(PromptPhase.Relearning, 0, Rating.Easy)]
    [InlineData(PromptPhase.Relearning, 1, Rating.Easy)]
    [InlineData(PromptPhase.Relearning, 2, Rating.Easy)]
    public void Answer_graduates_at_the_fsrs_interval(PromptPhase phase, int step, Rating rating)
    {
        var next = Answer(InStep(phase, step), rating, options: WithSteps(phase, Minutes(1, 10, 30))).State;

        var good = DaysAfter(Rating.Good, 0);
        AssertReview(next, rating == Rating.Good ? good : Math.Max(DaysAfter(Rating.Easy, 0), good + 1));
        Assert.Equal(3, next.Lapses);
    }

    [Fact]
    public void Easy_graduates_at_least_one_day_after_good()
    {
        var state = InStep(PromptPhase.Learning, 0) with { Memory = new MemoryState(0.001, 5) };

        AssertReview(Answer(state, Rating.Easy).State, 2);
    }

    [Fact]
    public void Easy_graduates_after_the_fuzzed_good_interval()
    {
        IntervalFuzz fuzz = (interval, minimum, maximum) => interval == 2 ? 20 : Math.Clamp(interval, minimum, maximum);

        AssertReview(Answer(PromptState.New, Rating.Easy, fuzz: fuzz).State, 21);
    }

    [Theory]
    [InlineData(10, 15)]
    [InlineData(2880, 4320)]
    [InlineData(5760, 7200)]
    public void Hard_on_a_single_step_waits_half_longer_up_to_a_day(int stepMinutes, int expectedMinutes)
    {
        var calendar = new StudyCalendar(TimeZoneInfo.Utc, 12);

        var next = Answer(
            PromptState.New,
            Rating.Hard,
            options: Options with { LearningSteps = Minutes(stepMinutes) },
            calendar: calendar).State;

        Assert.Equal(0, next.Step);
        Assert.Equal(Now.AddMinutes(expectedMinutes), next.DueAt);
    }

    [Fact]
    public void Good_on_a_single_step_graduates() =>
        AssertReview(
            Answer(PromptState.New, Rating.Good, options: Options with { LearningSteps = Minutes(1) }).State, 2);

    [Theory]
    [InlineData(959, 959)]
    [InlineData(960, 960)]
    [InlineData(961, 960)]
    [InlineData(1440, 960)]
    [InlineData(4320, 3840)]
    public void Step_that_reaches_a_later_study_day_is_due_at_its_start(int stepMinutes, int expectedMinutes)
    {
        var next = Answer(
            PromptState.New, Rating.Again, options: Options with { LearningSteps = Minutes(stepMinutes) }).State;

        Assert.Equal(PromptPhase.Learning, next.State);
        Assert.Equal(Now.AddMinutes(expectedMinutes), next.DueAt);
    }

    [Theory]
    [InlineData(Rating.Hard)]
    [InlineData(Rating.Good)]
    [InlineData(Rating.Easy)]
    public void Review_answer_uses_the_ordered_fsrs_intervals(Rating rating)
    {
        var intervals = Fsrs6.ReviewIntervals(Memory, 10, 0.9, 36500);

        var next = Answer(InReview(), rating).State;

        AssertReview(next, rating switch
        {
            Rating.Hard => intervals.Hard,
            Rating.Good => intervals.Good,
            _ => intervals.Easy,
        });
        Assert.Equal(Fsrs6.NextState(Memory, 10, rating), next.Memory);
        Assert.Equal(6, next.Reps);
        Assert.Equal(3, next.Lapses);
    }

    [Fact]
    public void Fuzzed_review_intervals_stay_ordered()
    {
        IntervalFuzz lowest = (_, minimum, _) => minimum;

        AssertReview(Answer(InReview(), Rating.Hard, fuzz: lowest).State, 1);
        AssertReview(Answer(InReview(), Rating.Good, fuzz: lowest).State, 2);
        AssertReview(Answer(InReview(), Rating.Easy, fuzz: lowest).State, 3);
    }

    [Theory]
    [InlineData(PromptPhase.Review)]
    [InlineData(PromptPhase.Learning)]
    public void Intervals_never_exceed_the_maximum(PromptPhase phase)
    {
        var state = phase == PromptPhase.Review ? InReview() : InStep(phase, 1);
        var options = Options with { MaximumInterval = 5 };

        AssertReview(Answer(state, Rating.Good, options: options).State, 5);
        AssertReview(Answer(state, Rating.Easy, options: options).State, 5);
    }

    [Fact]
    public void Lapse_enters_relearning() =>
        Assert.Equal(
            new PromptState(
                PromptPhase.Relearning,
                0,
                Now.AddMinutes(10),
                0,
                Fsrs6.NextState(Memory, 10, Rating.Again),
                Now,
                6,
                4),
            Answer(InReview(), Rating.Again).State);

    [Fact]
    public void Lapse_without_relearning_steps_stays_in_review()
    {
        var next = Answer(InReview(), Rating.Again, options: Options with { RelearningSteps = [] }).State;

        AssertReview(next, DaysAfter(Rating.Again, 10));
        Assert.Equal(4, next.Lapses);
    }

    [Fact]
    public void Lapse_without_relearning_steps_waits_at_least_one_day()
    {
        var state = InReview() with { Memory = new MemoryState(0.001, 5) };

        AssertReview(Answer(state, Rating.Again, options: Options with { RelearningSteps = [] }).State, 1);
    }

    [Theory]
    [InlineData(Rating.Again)]
    [InlineData(Rating.Hard)]
    [InlineData(Rating.Good)]
    [InlineData(Rating.Easy)]
    public void Relearning_prompt_goes_to_review_when_its_steps_were_removed(Rating rating)
    {
        var next = Answer(
            InStep(PromptPhase.Relearning, 0), rating, options: Options with { RelearningSteps = [] }).State;

        var days = DaysAfter(rating, 0);
        AssertReview(next, rating == Rating.Easy ? Math.Max(days, DaysAfter(Rating.Good, 0) + 1) : days);
        Assert.Equal(3, next.Lapses);
    }

    [Fact]
    public void Step_past_the_end_counts_as_the_last_step()
    {
        var state = InStep(PromptPhase.Learning, 4);

        var hard = Answer(state, Rating.Hard).State;

        Assert.Equal(1, hard.Step);
        Assert.Equal(Now.AddMinutes(10), hard.DueAt);
        AssertReview(Answer(state, Rating.Good).State, DaysAfter(Rating.Good, 0));
    }

    [Theory]
    [InlineData(PromptPhase.Learning, 0)]
    [InlineData(PromptPhase.Learning, 3)]
    [InlineData(PromptPhase.Relearning, 0)]
    [InlineData(PromptPhase.Relearning, 3)]
    [InlineData(PromptPhase.Review, 0)]
    [InlineData(PromptPhase.Review, 3)]
    public void Memory_is_updated_with_elapsed_study_days(PromptPhase phase, int elapsedDays)
    {
        var state = (phase == PromptPhase.Review ? InReview() : InStep(phase, 0)) with
        {
            LastReviewedAt = Now.AddDays(-elapsedDays),
        };

        foreach (var rating in Enum.GetValues<Rating>())
        {
            Assert.Equal(Fsrs6.NextState(Memory, elapsedDays, rating), Answer(state, rating).State.Memory);
        }
    }

    [Fact]
    public void Elapsed_days_count_day_starts_not_hours()
    {
        var state = InReview() with { LastReviewedAt = At(3, 59) };

        Assert.Equal(
            Fsrs6.NextState(Memory, 1, Rating.Good),
            Answer(state, Rating.Good, At(4, 0)).State.Memory);
    }

    [Fact]
    public void Last_review_in_the_future_counts_as_the_same_day()
    {
        var state = InReview() with { LastReviewedAt = Now.AddDays(2) };

        Assert.Equal(Fsrs6.NextState(Memory, 0, Rating.Good), Answer(state, Rating.Good).State.Memory);
    }

    [Fact]
    public void Times_are_stored_in_utc()
    {
        var next = Answer(PromptState.New, Rating.Again, Now.ToOffset(TimeSpan.FromHours(2))).State;

        Assert.Equal(TimeSpan.Zero, next.LastReviewedAt!.Value.Offset);
        Assert.Equal(TimeSpan.Zero, next.DueAt!.Value.Offset);
    }

    [Theory]
    [InlineData(7, true)]
    [InlineData(8, false)]
    public void Lapse_reports_a_leech(int lapsesBefore, bool expected) =>
        Assert.Equal(expected, Answer(InReview() with { Lapses = lapsesBefore }, Rating.Again).IsLeech);

    [Fact]
    public void Only_a_lapse_reports_a_leech()
    {
        Assert.False(Answer(InReview() with { Lapses = 8 }, Rating.Good).IsLeech);
        Assert.False(Answer(InStep(PromptPhase.Relearning, 0) with { Lapses = 8 }, Rating.Again).IsLeech);
    }

    [Theory]
    [InlineData(8, new[] { 8, 12, 16, 20 })]
    [InlineData(5, new[] { 5, 8, 11, 14, 17, 20 })]
    [InlineData(2, new[] { 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20 })]
    [InlineData(1, new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20 })]
    [InlineData(0, new int[0])]
    public void Leech_repeats_every_half_threshold(int threshold, int[] expected) =>
        Assert.Equal(expected, Enumerable.Range(1, 20).Where(lapses => Scheduler.IsLeech(lapses, threshold)));

    [Fact]
    public void Learning_steps_must_not_be_empty() =>
        Assert.Throws<ArgumentException>(() => Options with { LearningSteps = [] });

    private static AnswerResult Answer(
        PromptState state,
        Rating rating,
        DateTimeOffset? answeredAt = null,
        SchedulingOptions? options = null,
        StudyCalendar? calendar = null,
        IntervalFuzz? fuzz = null) =>
        Scheduler.Answer(
            state, rating, answeredAt ?? Now, options ?? Options, calendar ?? Calendar, fuzz ?? Math.Clamp);

    private static void AssertReview(PromptState state, int days)
    {
        Assert.Equal(PromptPhase.Review, state.State);
        Assert.Null(state.Step);
        Assert.Equal(days, state.ScheduledDays);
        Assert.Equal(DayStartIn(days), state.DueAt);
    }

    private static PromptState InStep(PromptPhase phase, int step) =>
        new(phase, step, Now, 0, Memory, Now.AddMinutes(-10), 5, 3);

    private static PromptState InReview() =>
        new(PromptPhase.Review, null, DayStartIn(0), 10, Memory, Now.AddDays(-10), 5, 3);

    private static SchedulingOptions WithSteps(PromptPhase phase, TimeSpan[] steps) =>
        phase == PromptPhase.Learning
            ? Options with { LearningSteps = steps }
            : Options with { RelearningSteps = steps };

    private static int DaysAfter(Rating rating, int elapsedDays) =>
        Fsrs6.ScheduledDays(Fsrs6.NextState(Memory, elapsedDays, rating).Stability, 0.9, 36500);

    private static DateTimeOffset DayStartIn(int days) => At(4, 0).AddDays(days);

    private static DateTimeOffset At(int hour, int minute) => new(2026, 6, 10, hour, minute, 0, TimeSpan.Zero);

    private static TimeSpan[] Minutes(params int[] minutes) =>
        [.. minutes.Select(value => TimeSpan.FromMinutes(value))];
}
