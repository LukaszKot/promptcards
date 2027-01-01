namespace PromptCards.Scheduling.UnitTests;

public class OutcomeTreeTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly StudyCalendar Calendar = new(TimeZoneInfo.Utc);
    private static readonly DateOnly Today = Calendar.StudyDay(Now);
    private static readonly Guid PromptId = new("3f2504e0-4f89-41d3-9a0c-0305e82c3301");
    private static readonly DueLoad Load = new([.. Enumerable.Range(0, 97).Select(day => day % 7)], [3, 20]);

    private static readonly PromptState Review = new(
        PromptPhase.Review, null, Calendar.DayStart(Today), 10, new MemoryState(10, 5), Now.AddDays(-10), 4, 0);

    private static readonly SchedulingOptions Options = new()
    {
        LearningSteps = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(10)],
        RelearningSteps = [TimeSpan.FromMinutes(10)],
        DesiredRetention = 0.9,
        MaximumInterval = 36500,
        LeechThreshold = 8,
    };

    [Fact]
    public void A_new_prompt_has_outcomes_for_three_answers_in_a_row() =>
        Assert.Equal([4, 12, 32], CountPerLevel(Build(PromptState.New)));

    [Fact]
    public void A_review_goes_deeper_only_after_a_lapse()
    {
        var outcomes = Build(Review);

        Assert.Equal([4, 4, 8], CountPerLevel(outcomes));
        Assert.NotNull(outcomes.Again.Next);
        Assert.Null(outcomes.Good.Next);
    }

    [Fact]
    public void Every_outcome_is_what_the_scheduler_gives_for_that_answer()
    {
        AssertScheduled(PromptState.New, Now, Build(PromptState.New));
        AssertScheduled(Review, Now, Build(Review));
    }

    [Fact]
    public void Intraday_outcomes_have_a_delay_and_reviews_a_due_day()
    {
        var outcomes = Build(PromptState.New);

        Assert.Equal((TimeSpan.FromMinutes(10), null, "10m"), (outcomes.Good.Delay, outcomes.Good.DueDay, outcomes.Good.Label));
        var easy = outcomes.Easy;
        Assert.Equal((null, Today.AddDays(easy.State.ScheduledDays), $"{easy.State.ScheduledDays}d"), (easy.Delay, easy.DueDay, easy.Label));
    }

    [Fact]
    public void A_step_that_crosses_the_day_start_is_due_that_day_and_goes_no_deeper()
    {
        var outcomes = Build(PromptState.New, Calendar.DayStart(Today.AddDays(1)).AddMinutes(-5));

        Assert.Equal((null, Today.AddDays(1), "1d"), (outcomes.Good.Delay, outcomes.Good.DueDay, outcomes.Good.Label));
        Assert.Equal(PromptPhase.Learning, outcomes.Good.State.State);
        Assert.Null(outcomes.Good.Next);
        Assert.NotNull(outcomes.Again.Next);
    }

    [Fact]
    public void Without_relearning_steps_a_lapse_goes_no_deeper()
    {
        var outcomes = Build(Review, options: Options with { RelearningSteps = [] });

        Assert.Equal([4], CountPerLevel(outcomes));
        Assert.Equal(PromptPhase.Review, outcomes.Again.State.State);
    }

    private static OutcomeSet Build(PromptState state, DateTimeOffset? answeredAt = null, SchedulingOptions? options = null) =>
        OutcomeTree.Build(PromptId, state, answeredAt ?? Now, options ?? Options, Calendar, Load);

    private static void AssertScheduled(PromptState state, DateTimeOffset answeredAt, OutcomeSet outcomes)
    {
        foreach (var (rating, outcome) in Rated(outcomes))
        {
            var fuzz = DeterministicFuzz.ForPrompt(PromptId, state.Reps, Load);
            Assert.Equal(Scheduler.Answer(state, rating, answeredAt, Options, Calendar, fuzz).State, outcome.State);
            if (outcome.Next is { } next)
            {
                AssertScheduled(outcome.State, outcome.State.DueAt!.Value, next);
            }
        }
    }

    private static List<int> CountPerLevel(OutcomeSet outcomes)
    {
        var counts = new List<int>();
        for (List<OutcomeSet> level = [outcomes]; level.Count > 0;)
        {
            var found = level.SelectMany(Rated).Select(rated => rated.Outcome).ToList();
            counts.Add(found.Count);
            level = [.. found.Select(outcome => outcome.Next).OfType<OutcomeSet>()];
        }

        return counts;
    }

    private static IEnumerable<(Rating Rating, Outcome Outcome)> Rated(OutcomeSet outcomes) =>
        [(Rating.Again, outcomes.Again), (Rating.Hard, outcomes.Hard), (Rating.Good, outcomes.Good), (Rating.Easy, outcomes.Easy)];
}
