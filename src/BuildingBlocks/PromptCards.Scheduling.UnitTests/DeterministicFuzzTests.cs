namespace PromptCards.Scheduling.UnitTests;

public class DeterministicFuzzTests
{
    private const int NoMaximum = 36500;
    private const double AlmostOne = 1 - 1e-12;

    private static readonly Guid PromptId = Guid.Parse("0197f3c2-5b1e-7a40-8c3d-1f2e3d4c5b6a");
    private static readonly DateTimeOffset Now = new(2026, 6, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly StudyCalendar Calendar = new(TimeZoneInfo.Utc);

    private static readonly SchedulingOptions Options = new()
    {
        LearningSteps = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(10)],
        RelearningSteps = [TimeSpan.FromMinutes(10)],
        DesiredRetention = 0.9,
        MaximumInterval = NoMaximum,
        LeechThreshold = 8,
    };

    [Theory]
    [InlineData(0, 14)]
    [InlineData(0.5, 17)]
    [InlineData(0.99, 20)]
    public void Seventeen_days_matches_ankis_example(double fraction, int expected) =>
        Assert.Equal(expected, Fuzz(17, fraction));

    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(2, 2, 2)]
    [InlineData(3, 2, 4)]
    [InlineData(7, 5, 9)]
    [InlineData(10, 8, 12)]
    [InlineData(20, 17, 23)]
    [InlineData(90, 84, 96)]
    [InlineData(100, 93, 107)]
    public void Range_follows_the_bands(int interval, int lowest, int highest)
    {
        Assert.Equal(lowest, Fuzz(interval, 0));
        Assert.Equal(highest, Fuzz(interval, AlmostOne));
    }

    [Theory]
    [InlineData(17, 16, NoMaximum, 16, 20)]
    [InlineData(17, 1, 18, 14, 18)]
    [InlineData(17, 20, NoMaximum, 20, 21)]
    [InlineData(17, 1, 14, 14, 14)]
    [InlineData(2, 2, NoMaximum, 2, 2)]
    [InlineData(5, 5, 5, 5, 5)]
    [InlineData(100, 98, 102, 98, 102)]
    public void Range_is_clamped_and_widened_when_it_is_a_single_day(
        int interval, int minimum, int maximum, int lowest, int highest)
    {
        Assert.Equal(lowest, Fuzz(interval, 0, minimum: minimum, maximum: maximum));
        Assert.Equal(highest, Fuzz(interval, AlmostOne, minimum: minimum, maximum: maximum));
    }

    [Fact]
    public void Result_stays_within_the_limits()
    {
        foreach (var load in new[] { DueLoad.None, BusyLoad })
        {
            foreach (var fraction in new[] { 0, 0.25, 0.5, 0.75, AlmostOne })
            {
                for (var interval = 1; interval <= 120; interval++)
                {
                    foreach (var (minimum, maximum) in new[]
                    {
                        (1, NoMaximum), (interval, NoMaximum), (1, interval), (interval, interval),
                    })
                    {
                        Assert.InRange(Fuzz(interval, fraction, load, minimum, maximum), minimum, maximum);
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000", 0, 0.8682828961161448)]
    [InlineData("0197f3c2-5b1e-7a40-8c3d-1f2e3d4c5b6a", 0, 0.7371737721389594)]
    [InlineData("0197f3c2-5b1e-7a40-8c3d-1f2e3d4c5b6a", 1, 0.6166609695181986)]
    [InlineData("0197f3c2-5b1e-7a40-8c3d-1f2e3d4c5b6a", 300, 0.4107227422166233)]
    public void Fraction_never_changes_for_the_same_prompt_and_reps(string promptId, int reps, double expected) =>
        Assert.Equal(expected, DeterministicFuzz.Fraction(Guid.Parse(promptId), reps));

    [Fact]
    public void Fractions_are_spread_evenly()
    {
        var counts = new int[10];
        for (var reps = 0; reps < 10_000; reps++)
        {
            var fraction = DeterministicFuzz.Fraction(PromptId, reps);
            Assert.InRange(fraction, 0, AlmostOne);
            counts[(int)(fraction * 10)]++;
        }

        Assert.All(counts, count => Assert.InRange(count, 850, 1150));
    }

    [Fact]
    public void Prompt_fuzz_uses_its_fraction()
    {
        for (var reps = 0; reps < 50; reps++)
        {
            var expected = Fuzz(60, DeterministicFuzz.Fraction(PromptId, reps), BusyLoad);

            Assert.Equal(expected, DeterministicFuzz.ForPrompt(PromptId, reps, BusyLoad)(60, 1, NoMaximum));
        }
    }

    [Theory]
    [InlineData(1, 15, 0.0002962962962962963)]
    [InlineData(1, 17, 0.0002035416242621616)]
    [InlineData(2, 17, 4.586049575670824e-05)]
    [InlineData(10, 17, 1.4409643484309751e-06)]
    [InlineData(1, 19, 0.0001457938474996355)]
    public void Busy_day_weighs_less_with_more_prompts_and_a_longer_interval(int count, int day, double weight) =>
        AssertWeight(weight, day, Load((day, count)));

    [Theory]
    [InlineData(0, 1e-6)]
    [InlineData(1, 0.2)]
    [InlineData(2, 0.4)]
    [InlineData(3, 0.6)]
    [InlineData(4, 0.8)]
    [InlineData(5, 1)]
    [InlineData(6, 1)]
    public void Busy_day_weighs_less_near_a_sibling(int distance, double modifier)
    {
        var weight = modifier / (17 * 17 * 17);

        AssertWeight(weight, 17, Load((17, 1)) with { SiblingDays = [17 - distance] });
        AssertWeight(weight, 17, Load((17, 1)) with { SiblingDays = [17 + distance] });
    }

    [Fact]
    public void Sibling_modifiers_multiply() =>
        AssertWeight(0.2 * 0.6 / (17 * 17 * 17), 17, Load((17, 1)) with { SiblingDays = [16, 20] });

    [Fact]
    public void Only_intervals_up_to_90_days_are_balanced()
    {
        var load = new DueLoad([.. Enumerable.Repeat(50, 96)], []);

        Assert.Equal(96, Fuzz(90, 0.5, load));
        Assert.Equal(91, Fuzz(91, 0.5, load));
    }

    [Fact]
    public void Review_answers_stay_ordered()
    {
        var state = new PromptState(
            PromptPhase.Review, null, Now, 10, new MemoryState(10, 5), Now.AddDays(-10), 5, 0);

        for (var reps = 0; reps < 200; reps++)
        {
            var fuzz = DeterministicFuzz.ForPrompt(PromptId, reps, BusyLoad);
            var hard = Answer(state, Rating.Hard, fuzz).ScheduledDays;
            var good = Answer(state, Rating.Good, fuzz).ScheduledDays;
            var easy = Answer(state, Rating.Easy, fuzz).ScheduledDays;

            Assert.True(hard < good && good < easy, $"reps {reps}: {hard}, {good}, {easy}");
        }
    }

    [Theory]
    [InlineData(PromptPhase.Learning)]
    [InlineData(PromptPhase.Relearning)]
    public void Step_delays_are_not_fuzzed(PromptPhase phase)
    {
        var state = new PromptState(phase, 0, Now, 0, new MemoryState(10, 5), Now, 5, 1);

        for (var reps = 0; reps < 20; reps++)
        {
            var next = Answer(state, Rating.Again, DeterministicFuzz.ForPrompt(PromptId, reps, BusyLoad));

            Assert.Equal(Now.AddMinutes(phase == PromptPhase.Learning ? 1 : 10), next.DueAt);
        }
    }

    private static DueLoad BusyLoad { get; } =
        new([.. Enumerable.Range(0, 100).Select(day => day * 7 % 5)], [8, 16, 58]);

    private static int Fuzz(
        int interval, double fraction, DueLoad? load = null, int minimum = 1, int maximum = NoMaximum) =>
        DeterministicFuzz.WithFraction(fraction, load ?? DueLoad.None)(interval, minimum, maximum);

    private static PromptState Answer(PromptState state, Rating rating, IntervalFuzz fuzz) =>
        Scheduler.Answer(state, rating, Now, Options, Calendar, fuzz).State;

    private static DueLoad Load((int Day, int Count) busy) =>
        new([.. Enumerable.Range(0, 30).Select(day => day == busy.Day ? busy.Count : 0)], []);

    private static void AssertWeight(double weight, int day, DueLoad load)
    {
        const double margin = 1e-13;
        const int otherDays = 6;
        var start = (day - 14) / (otherDays + weight);
        var end = (day - 14 + weight) / (otherDays + weight);

        Assert.Equal(day - 1, Fuzz(17, start - margin, load));
        Assert.Equal(day, Fuzz(17, start + margin, load));
        Assert.Equal(day, Fuzz(17, end - margin, load));
        Assert.Equal(day + 1, Fuzz(17, end + margin, load));
    }
}
