namespace PromptCards.Scheduling.UnitTests;

public class QueueBuilderTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly StudyCalendar Calendar = new(TimeZoneInfo.Utc);
    private static readonly DateOnly Today = Calendar.StudyDay(Now);
    private static readonly Guid Root = Id(1000);
    private static readonly Guid Child = Id(1001);
    private static readonly Guid OtherChild = Id(1002);
    private static readonly Guid Grandchild = Id(1003);

    private static readonly QueueOptions Options = new()
    {
        NewPerDay = 20,
        ReviewsPerDay = 200,
        NewIgnoresReviewLimit = false,
        BuryNew = true,
        BuryReviews = true,
        BuryInterdayLearning = true,
        NewMix = QueueMix.After,
        InterdayLearningMix = QueueMix.After,
    };

    [Fact]
    public void Empty_input_gives_an_empty_queue()
    {
        var queue = Build([Deck()], []);

        Assert.Empty(queue.Main);
        Assert.Empty(queue.IntradayLearning);
        Assert.Equal(new QueueCounts(0, 0, 0), queue.Counts);
    }

    [Theory]
    [InlineData(3, 10, 3)]
    [InlineData(10, 3, 3)]
    [InlineData(0, 10, 0)]
    public void New_limit_is_the_lowest_from_the_deck_up_to_the_studied_deck(int root, int child, int expected)
    {
        var queue = Build(
            [Deck(Options with { NewPerDay = root }), Deck(Options with { NewPerDay = child }, Child, Root)],
            Many(12, i => New(i, deck: Child)));

        Assert.Equal(expected, queue.Counts.New);
        Assert.Equal(expected, queue.Main.Count);
    }

    [Theory]
    [InlineData(3, 10, 3)]
    [InlineData(10, 3, 3)]
    [InlineData(0, 10, 0)]
    public void Review_limit_is_the_lowest_from_the_deck_up_to_the_studied_deck(int root, int child, int expected)
    {
        var queue = Build(
            [Deck(Options with { ReviewsPerDay = root }), Deck(Options with { ReviewsPerDay = child }, Child, Root)],
            Many(12, i => Review(i, deck: Child)));

        Assert.Equal(expected, queue.Counts.Review);
    }

    [Fact]
    public void A_deck_between_the_prompt_and_the_studied_deck_limits_it_too()
    {
        var queue = Build(
            [Deck(), Deck(Options with { NewPerDay = 2 }, Child, Root), Deck(Options, Grandchild, Child)],
            Many(5, i => New(i, deck: Grandchild)));

        Assert.Equal(2, queue.Counts.New);
    }

    [Fact]
    public void Subdecks_share_their_parents_limit()
    {
        var queue = Build(
            [
                Deck(Options with { NewPerDay = 5 }),
                Deck(Options with { NewPerDay = 3 }, Child, Root),
                Deck(Options, OtherChild, Root),
            ],
            [.. Many(10, i => New(i, deck: Child)), .. Many(10, i => New(100 + i, deck: OtherChild))]);

        Assert.Equal(3, queue.Main.Count(c => c.DeckId == Child));
        Assert.Equal(2, queue.Main.Count(c => c.DeckId == OtherChild));
    }

    [Fact]
    public void A_full_subdeck_does_not_stop_its_siblings()
    {
        var queue = Build(
            [Deck(), Deck(Options with { ReviewsPerDay = 0 }, Child, Root), Deck(Options, OtherChild, Root)],
            [.. Many(3, i => Review(i, deck: Child)), .. Many(3, i => Review(10 + i, deck: OtherChild))]);

        Assert.All(queue.Main, c => Assert.Equal(OtherChild, c.DeckId));
        Assert.Equal(3, queue.Counts.Review);
    }

    [Fact]
    public void Decks_above_the_studied_deck_do_not_limit_it()
    {
        var queue = QueueBuilder.Build(
            Child, [Deck(Options, Child, Root)], Many(5, i => New(i, deck: Child)), Now, Calendar);

        Assert.Equal(5, queue.Counts.New);
    }

    [Fact]
    public void Done_counts_of_subdecks_use_up_their_ancestors_limits()
    {
        var limits = Options with { NewPerDay = 10, ReviewsPerDay = 20 };
        var queue = Build(
            [
                Deck(limits, newDone: 1, reviewsDone: 2),
                Deck(limits, Child, Root, newDone: 2, reviewsDone: 3),
                Deck(limits, Grandchild, Child, newDone: 3, reviewsDone: 4),
            ],
            [.. Many(30, i => New(i)), .. Many(30, i => Review(100 + i))]);

        Assert.Equal(20 - (2 + 3 + 4) - (1 + 2 + 3), queue.Counts.Review);
        Assert.Equal(0, queue.Counts.New);
    }

    [Fact]
    public void Done_counts_of_a_subdeck_do_not_use_up_its_siblings_limits()
    {
        var limits = Options with { NewPerDay = 5 };
        var queue = Build(
            [Deck(), Deck(limits, Child, Root, newDone: 5), Deck(limits, OtherChild, Root)],
            Many(10, i => New(i, deck: OtherChild)));

        Assert.Equal(5, queue.Counts.New);
    }

    [Fact]
    public void Doing_more_than_the_limit_leaves_nothing()
    {
        var queue = Build(
            [Deck(Options with { NewPerDay = 5, ReviewsPerDay = 10 }, newDone: 7, reviewsDone: 15)],
            [.. Many(5, i => New(i)), .. Many(5, i => Review(10 + i)), .. Many(5, i => Interday(20 + i))]);

        Assert.Empty(queue.Main);
    }

    [Theory]
    [InlineData(6, 4, 2)]
    [InlineData(3, 3, 0)]
    [InlineData(20, 4, 4)]
    public void Interday_learning_takes_review_slots_before_reviews(int limit, int learning, int reviews)
    {
        var queue = Build(
            [Deck(Options with { ReviewsPerDay = limit })],
            [.. Many(4, i => Review(i)), .. Many(4, i => Interday(10 + i))]);

        Assert.Equal(new QueueCounts(0, learning, reviews), queue.Counts);
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 5)]
    public void New_prompts_need_review_slots_unless_they_ignore_the_limit(bool ignore, int expected)
    {
        var queue = Build(
            [Deck(Options with { ReviewsPerDay = 6, NewIgnoresReviewLimit = ignore })],
            [.. Many(5, i => New(i)), .. Many(4, i => Review(10 + i))]);

        Assert.Equal(new QueueCounts(expected, 0, 4), queue.Counts);
    }

    [Theory]
    [InlineData(false, 7)]
    [InlineData(true, 10)]
    public void New_prompts_done_today_use_review_slots_unless_they_ignore_the_limit(bool ignore, int expected)
    {
        var queue = Build(
            [Deck(Options with { ReviewsPerDay = 10, NewIgnoresReviewLimit = ignore }, newDone: 3)],
            Many(20, i => Review(i)));

        Assert.Equal(expected, queue.Counts.Review);
    }

    [Fact]
    public void New_prompts_ignore_the_review_limit_only_in_decks_that_say_so()
    {
        var queue = Build(
            [
                Deck(Options with { ReviewsPerDay = 2 }),
                Deck(Options with { ReviewsPerDay = 0, NewIgnoresReviewLimit = true }, Child, Root),
            ],
            Many(5, i => New(i, deck: Child)));

        Assert.Equal(2, queue.Counts.New);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    public void New_siblings_are_buried_when_the_option_is_on(bool bury, int expected)
    {
        var queue = Build(
            [Deck(Options with { BuryNew = bury, BuryReviews = false, BuryInterdayLearning = false })],
            [New(1, card: 1), New(2, card: 1)]);

        Assert.Equal(Prompts(Enumerable.Range(1, expected)), Prompts(queue.Main));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    public void Review_siblings_are_buried_when_the_option_is_on(bool bury, int expected)
    {
        var queue = Build(
            [Deck(Options with { BuryNew = false, BuryReviews = bury, BuryInterdayLearning = false })],
            [Review(1, card: 1, overdueDays: 1), Review(2, card: 1)]);

        Assert.Equal(Prompts(Enumerable.Range(1, expected)), Prompts(queue.Main));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    public void Interday_learning_siblings_are_buried_when_the_option_is_on(bool bury, int expected)
    {
        var queue = Build(
            [Deck(Options with { BuryNew = false, BuryReviews = false, BuryInterdayLearning = bury })],
            [Interday(1, card: 1, overdueDays: 1), Interday(2, card: 1)]);

        Assert.Equal(Prompts(Enumerable.Range(1, expected)), Prompts(queue.Main));
    }

    [Fact]
    public void The_sibling_gathered_first_wins()
    {
        var queue = Build(
            [Deck()],
            [
                New(1, card: 1), Review(2, card: 1), Interday(3, card: 1),
                New(4, card: 2), Review(5, card: 2),
            ]);

        Assert.Equal(Prompts([5, 3]), Prompts(queue.Main));
        Assert.Equal(new QueueCounts(0, 1, 1), queue.Counts);
    }

    [Fact]
    public void Intraday_learning_buries_its_siblings_but_is_never_buried()
    {
        var queue = Build(
            [Deck()],
            [
                New(1, card: 1), Review(2, card: 1), Interday(3, card: 1),
                Intraday(4, card: 1, dueInMinutes: 5), Intraday(5, card: 1, dueInMinutes: 10),
            ]);

        Assert.Empty(queue.Main);
        Assert.Equal(Prompts([4, 5]), Prompts(queue.IntradayLearning));
    }

    [Fact]
    public void A_buried_prompt_does_not_use_the_limit()
    {
        var queue = Build(
            [Deck(Options with { NewPerDay = 2 })],
            [New(1, card: 1), New(2, card: 1), New(3, card: 2), New(4, card: 3)]);

        Assert.Equal(Prompts([1, 3]), Prompts(queue.Main));
    }

    [Fact]
    public void A_prompt_left_out_by_the_limit_does_not_bury_its_siblings()
    {
        var queue = Build(
            [Deck(Options with { ReviewsPerDay = 0, NewIgnoresReviewLimit = true })],
            [Review(1, card: 1), New(2, card: 1)]);

        Assert.Equal(Prompts([2]), Prompts(queue.Main));
    }

    [Fact]
    public void Burying_follows_the_preset_of_the_prompts_deck()
    {
        var queue = Build(
            [Deck(), Deck(Options with { BuryNew = false }, Child, Root)],
            [New(1, card: 1), New(2, card: 1), New(3, card: 2, deck: Child), New(4, card: 2, deck: Child)]);

        Assert.Equal(Prompts([1, 3, 4]), Prompts(queue.Main));
    }

    [Theory]
    [InlineData(QueueMix.Before, QueueMix.Before, "NNNLLRRR")]
    [InlineData(QueueMix.Before, QueueMix.After, "NNNRRRLL")]
    [InlineData(QueueMix.Before, QueueMix.Mixed, "NNNRLRLR")]
    [InlineData(QueueMix.After, QueueMix.Before, "LLRRRNNN")]
    [InlineData(QueueMix.After, QueueMix.After, "RRRLLNNN")]
    [InlineData(QueueMix.After, QueueMix.Mixed, "RLRLRNNN")]
    [InlineData(QueueMix.Mixed, QueueMix.Before, "LNLRNRNR")]
    [InlineData(QueueMix.Mixed, QueueMix.After, "RNRRNLNL")]
    [InlineData(QueueMix.Mixed, QueueMix.Mixed, "RNLRNLNR")]
    public void Interday_learning_is_mixed_with_reviews_then_new_with_both(
        QueueMix newMix, QueueMix learningMix, string expected)
    {
        var queue = Build(
            [Deck(Options with { NewMix = newMix, InterdayLearningMix = learningMix })],
            [.. Many(3, i => New(i)), .. Many(3, i => Review(10 + i)), .. Many(2, i => Interday(20 + i))]);

        Assert.Equal(expected, Kinds(queue));
    }

    [Theory]
    [InlineData(8, 2, "RRRNRRRNRR")]
    [InlineData(2, 8, "NNRNNNRNNN")]
    [InlineData(1, 1, "RN")]
    [InlineData(3, 0, "RRR")]
    [InlineData(0, 3, "NNN")]
    public void Mixing_spreads_the_shorter_list_evenly(int reviews, int news, string expected)
    {
        var queue = Build(
            [Deck(Options with { NewMix = QueueMix.Mixed })],
            [.. Many(reviews, i => Review(i)), .. Many(news, i => New(100 + i))]);

        Assert.Equal(expected, Kinds(queue));
    }

    [Fact]
    public void Mixing_follows_the_studied_decks_preset()
    {
        var queue = Build(
            [Deck(Options with { NewMix = QueueMix.Before }), Deck(Options, Child, Root)],
            [Review(1, deck: Child), New(2, deck: Child)]);

        Assert.Equal("NR", Kinds(queue));
    }

    [Fact]
    public void Reviews_are_ordered_by_due_day_then_in_a_random_order_that_is_stable_within_the_day()
    {
        var candidates = Many(40, i => Review(i, overdueDays: i % 2));
        var queue = Build([Deck()], candidates);
        var later = QueueBuilder.Build(Root, [Deck()], candidates.Reverse(), Now.AddHours(3), Calendar);
        var tomorrow = QueueBuilder.Build(Root, [Deck()], candidates, Now.AddDays(1), Calendar);

        Assert.Equal(queue.Main.OrderBy(c => c.State.DueAt).Select(c => c.State.DueAt), queue.Main.Select(c => c.State.DueAt));
        Assert.NotEqual(Prompts(queue.Main.Take(20).OrderBy(c => c.PromptId)), Prompts(queue.Main.Take(20)));
        Assert.Equal(Prompts(queue.Main), Prompts(later.Main));
        Assert.NotEqual(Prompts(queue.Main), Prompts(tomorrow.Main));
    }

    [Fact]
    public void Interday_learning_is_ordered_by_due_day()
    {
        var queue = Build([Deck()], [Interday(1), Interday(2, overdueDays: 2), Interday(3, overdueDays: 1)]);

        Assert.Equal(Prompts([2, 3, 1]), Prompts(queue.Main));
    }

    [Fact]
    public void New_prompts_are_ordered_by_position_then_ordinal()
    {
        var queue = Build(
            [Deck(Options with { BuryNew = false })],
            [
                New(1, card: 1, position: 5, ordinal: 1),
                New(2, card: 1, position: 5, ordinal: 0),
                New(3, card: 2, position: -1),
                New(4, card: 3, position: 2),
            ]);

        Assert.Equal(Prompts([3, 4, 2, 1]), Prompts(queue.Main));
    }

    [Fact]
    public void Suspended_buried_and_trashed_prompts_are_skipped_and_do_not_bury_siblings()
    {
        var queue = Build(
            [Deck()],
            [
                Review(1, card: 1) with { Suspended = true },
                Interday(2, card: 1) with { BuriedUntil = Now.AddHours(1) },
                Intraday(3, card: 1, dueInMinutes: 0) with { Trashed = true },
                Intraday(4, card: 1, dueInMinutes: 0) with { Suspended = true },
                New(5, card: 1),
            ]);

        Assert.Equal(Prompts([5]), Prompts(queue.Main));
        Assert.Empty(queue.IntradayLearning);
    }

    [Fact]
    public void Burying_ends_at_the_buried_until_time()
    {
        var queue = Build([Deck()], [Review(1) with { BuriedUntil = Now }]);

        Assert.Single(queue.Main);
    }

    [Fact]
    public void Prompts_due_after_today_are_left_out()
    {
        var queue = Build(
            [Deck()],
            [Review(1, overdueDays: -1), Interday(2, overdueDays: -1), Review(3), Interday(4)]);

        Assert.Equal(Prompts([3, 4]), Prompts(queue.Main));
    }

    [Fact]
    public void Intraday_learning_is_ordered_by_due_time_and_not_limited()
    {
        var queue = Build(
            [Deck(Options with { NewPerDay = 0, ReviewsPerDay = 0 })],
            [Intraday(1, dueInMinutes: 15), Intraday(2, dueInMinutes: -5), Intraday(3, dueInMinutes: 0)]);

        Assert.Equal(Prompts([2, 3, 1]), Prompts(queue.IntradayLearning));
        Assert.Empty(queue.Main);
    }

    [Fact]
    public void Only_intraday_learning_due_within_the_learn_ahead_limit_is_counted()
    {
        var queue = Build(
            [Deck()],
            [Intraday(1, dueInMinutes: 20), Intraday(2, dueInMinutes: 20.1), Interday(3)]);

        Assert.Equal(2, queue.IntradayLearning.Count);
        Assert.Equal(new QueueCounts(0, 2, 0), queue.Counts);
    }

    [Theory]
    [InlineData(PromptPhase.Learning)]
    [InlineData(PromptPhase.Relearning)]
    public void An_intraday_step_left_from_yesterday_stays_intraday(PromptPhase phase)
    {
        var due = Now.AddDays(-1);
        var queue = Build([Deck()], [Prompt(1, State(phase, due, due.AddMinutes(-10)))]);

        Assert.Single(queue.IntradayLearning);
        Assert.Empty(queue.Main);
    }

    [Theory]
    [InlineData(60, true)]
    [InlineData(24 * 60, false)]
    public void Steps_set_by_the_scheduler_go_to_the_right_list(int stepMinutes, bool intraday)
    {
        var options = new SchedulingOptions
        {
            LearningSteps = [TimeSpan.FromMinutes(stepMinutes)],
            RelearningSteps = [],
            DesiredRetention = 0.9,
            MaximumInterval = 36500,
            LeechThreshold = 8,
        };
        var state = Scheduler.Answer(
            PromptState.New, Rating.Again, Now, options, Calendar, DeterministicFuzz.WithFraction(0, DueLoad.None)).State;

        var queue = QueueBuilder.Build(Root, [Deck()], [Prompt(1, state)], state.DueAt!.Value, Calendar);

        Assert.Equal(intraday ? 1 : 0, queue.IntradayLearning.Count);
        Assert.Equal(intraday ? 0 : 1, queue.Main.Count);
        Assert.Equal(1, queue.Counts.Learning);
    }

    [Fact]
    public void Each_day_adds_its_own_batch_within_the_limits_to_the_days_before()
    {
        var days = BuildDays(
            3,
            [Deck(Options with { NewPerDay = 2, ReviewsPerDay = 3 })],
            [.. Many(5, i => New(i)), Review(10), Review(11, overdueDays: -1), Review(12, overdueDays: -2), Review(13, overdueDays: -3)]);

        Assert.Equal([Today, Today.AddDays(1), Today.AddDays(2)], days.Select(day => day.StudyDay));
        Assert.Equal([Now, DayStart(1), DayStart(2)], days.Select(day => day.StartsAt));
        Assert.Equal(Prompts([10, 1, 2]), Prompts(days[0].Queue.Main));
        Assert.Equal(Prompts([10, 1, 2, 11, 3, 4]), Prompts(days[1].Queue.Main));
        Assert.Equal(Prompts([10, 1, 2, 11, 3, 4, 12, 5]), Prompts(days[2].Queue.Main));
        Assert.Equal([new(2, 0, 1), new(4, 0, 2), new(5, 0, 3)], days.Select(day => day.Queue.Counts));
    }

    [Fact]
    public void Work_done_today_lowers_only_todays_limits()
    {
        var days = BuildDays(2, [Deck(Options with { NewPerDay = 2 }, newDone: 2)], Many(5, i => New(i)));

        Assert.Equal([0, 2], days.Select(day => day.Queue.Counts.New));
    }

    [Fact]
    public void Siblings_and_buried_prompts_join_the_next_days_batch()
    {
        var days = BuildDays(2, [Deck()], [New(1, card: 1), New(2, card: 1), New(3) with { BuriedUntil = DayStart(1) }]);

        Assert.Equal(Prompts([1]), Prompts(days[0].Queue.Main));
        Assert.Equal(Prompts([1, 2, 3]), Prompts(days[1].Queue.Main));
    }

    [Fact]
    public void Siblings_of_an_answered_prompt_wait_until_tomorrow()
    {
        var days = BuildDays(2, [Deck()], [Answered(New(1)), Answered(Review(2)), Answered(Interday(3)), New(4)]);

        Assert.Equal(Prompts([4]), Prompts(days[0].Queue.Main));
        Assert.Equal(Prompts([1, 2, 3, 4]), Prompts(days[1].Queue.Main).Order());
    }

    [Fact]
    public void Siblings_of_an_answered_prompt_stay_when_the_preset_does_not_bury_their_kind()
    {
        QueueCandidate[] candidates = [Answered(New(1)), Answered(Review(2)), Answered(Interday(3))];

        Assert.Equal(Prompts([1]), Prompts(Build([Deck(Options with { BuryNew = false })], candidates).Main));
        Assert.Equal(Prompts([2]), Prompts(Build([Deck(Options with { BuryReviews = false })], candidates).Main));
        Assert.Equal(Prompts([3]), Prompts(Build([Deck(Options with { BuryInterdayLearning = false })], candidates).Main));
    }

    [Fact]
    public void Intraday_learning_stays_when_a_sibling_was_answered() =>
        Assert.Equal(Prompts([1]), Prompts(Build([Deck()], [Answered(Intraday(1, 5))]).IntradayLearning));

    [Fact]
    public void Later_days_keep_intraday_learning_by_due_time_and_count_all_of_it()
    {
        var days = BuildDays(
            2, [Deck()], [Intraday(1, 60), Intraday(2, 5) with { BuriedUntil = DayStart(1) }, Interday(3, overdueDays: -1)]);

        Assert.Equal(Prompts([1]), Prompts(days[0].Queue.IntradayLearning));
        Assert.Equal(0, days[0].Queue.Counts.Learning);
        Assert.Equal(Prompts([2, 1]), Prompts(days[1].Queue.IntradayLearning));
        Assert.Equal(Prompts([3]), Prompts(days[1].Queue.Main));
        Assert.Equal(3, days[1].Queue.Counts.Learning);
    }

    private static IReadOnlyList<DayQueue> BuildDays(int days, QueueDeck[] decks, QueueCandidate[] candidates) =>
        QueueBuilder.BuildDays(Root, decks, candidates, Now, Calendar, days);

    private static StudyQueue Build(QueueDeck[] decks, QueueCandidate[] candidates) =>
        QueueBuilder.Build(Root, decks, candidates, Now, Calendar);

    private static QueueDeck Deck(
        QueueOptions? options = null, Guid? id = null, Guid? parent = null, int newDone = 0, int reviewsDone = 0) =>
        new(id ?? Root, parent, options ?? Options, newDone, reviewsDone);

    private static QueueCandidate New(
        int id, int? card = null, Guid? deck = null, int? position = null, int ordinal = 0) =>
        Prompt(id, PromptState.New, card, deck) with { NewPosition = position ?? id, Ordinal = ordinal };

    private static QueueCandidate Review(int id, int? card = null, Guid? deck = null, int overdueDays = 0) =>
        Prompt(id, State(PromptPhase.Review, DayStart(-overdueDays), DayStart(-overdueDays - 5)), card, deck);

    private static QueueCandidate Interday(int id, int? card = null, int overdueDays = 0) =>
        Prompt(id, State(PromptPhase.Learning, DayStart(-overdueDays), DayStart(-overdueDays - 1)), card);

    private static QueueCandidate Intraday(int id, double dueInMinutes, int? card = null) =>
        Prompt(id, State(PromptPhase.Learning, Now.AddMinutes(dueInMinutes), Now.AddMinutes(-30)), card);

    private static QueueCandidate Answered(QueueCandidate sibling) => sibling with { SiblingAnsweredToday = true };

    private static QueueCandidate Prompt(int id, PromptState state, int? card = null, Guid? deck = null) =>
        new(Id(id), Id(5000 + (card ?? id + 500)), deck ?? Root, 0, null, state, false, null, false);

    private static PromptState State(PromptPhase phase, DateTimeOffset due, DateTimeOffset last) =>
        new(phase, null, due, 0, new MemoryState(10, 5), last, 1, 0);

    private static DateTimeOffset DayStart(int daysFromToday) => Calendar.DayStart(Today.AddDays(daysFromToday));

    private static QueueCandidate[] Many(int count, Func<int, QueueCandidate> create) =>
        [.. Enumerable.Range(1, count).Select(create)];

    private static Guid Id(int value) => new(value, 0, 0, new byte[8]);

    private static IEnumerable<Guid> Prompts(IEnumerable<int> ids) => ids.Select(Id);

    private static IEnumerable<Guid> Prompts(IEnumerable<QueueCandidate> prompts) => prompts.Select(p => p.PromptId);

    private static string Kinds(StudyQueue queue) => string.Concat(queue.Main.Select(c => c.State.State switch
    {
        PromptPhase.New => 'N',
        PromptPhase.Review => 'R',
        _ => 'L',
    }));
}
