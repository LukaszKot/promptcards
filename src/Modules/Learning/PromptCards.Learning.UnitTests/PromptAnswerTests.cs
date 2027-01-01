using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.Entities;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Scheduling;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.UnitTests;

public class PromptAnswerTests
{
    private static readonly DateTimeOffset Start = new(2026, 6, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly StudyCalendar Calendar = new(TimeZoneInfo.Utc);

    private static readonly SchedulingOptions Options = new()
    {
        LearningSteps = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(10)],
        RelearningSteps = [TimeSpan.FromMinutes(10)],
        DesiredRetention = 0.9,
        MaximumInterval = 36500,
        LeechThreshold = 8,
    };

    private static readonly ReplayRules Rules = new(Options, LeechAction.TagAndSuspend, Calendar, _ => DueLoad.None);

    private static readonly PromptState InReview = new(
        PromptPhase.Review, null, Calendar.DayStart(new DateOnly(2026, 6, 20)), 10, new MemoryState(10, 5), Start, 3, 0);

    [Fact]
    public void An_answer_is_scheduled_and_recorded()
    {
        var prompt = Create();
        var before = prompt.TakeSnapshot();
        var answer = AnswerAt(Start, Rating.Good);

        var recorded = prompt.Answer(answer, [], Rules, hasLeechTag: false).Value;

        Assert.Equal(Expected(prompt, PromptState.New, answer), prompt.Schedule.ToPromptState());
        Assert.Equal((prompt.Id, prompt.UserId, prompt.ContentVersion), (recorded.PromptId, recorded.UserId, recorded.ContentVersion));
        Assert.Equal((ReviewKind.Learn, Rating.Good, null), (recorded.Kind, recorded.Rating, recorded.Reason));
        Assert.Equal((answer.AnsweredAt, answer.ReceivedAt), (recorded.AnsweredAt, recorded.ReceivedAt));
        Assert.Equal((answer.Duration, answer.DeviceId, answer.ClientEventId), (recorded.Duration, recorded.DeviceId, recorded.ClientEventId));
        Assert.Equal((before, prompt.TakeSnapshot()), (recorded.StateBefore, recorded.StateAfter));
    }

    [Theory]
    [InlineData(PromptPhase.Learning, ReviewKind.Learn)]
    [InlineData(PromptPhase.Review, ReviewKind.Review)]
    [InlineData(PromptPhase.Relearning, ReviewKind.Relearn)]
    public void The_kind_follows_the_state_before_the_answer(PromptPhase phase, ReviewKind expected)
    {
        var prompt = Create(InReview with { State = phase });

        Assert.Equal(expected, Apply(prompt, AnswerAt(Start.AddDays(10), Rating.Good)).Kind);
    }

    [Fact]
    public void The_due_load_is_that_of_the_answer_s_study_day()
    {
        var days = new List<DateOnly>();
        var rules = Rules with
        {
            LoadOn = day =>
            {
                days.Add(day);
                return DueLoad.None;
            },
        };
        var prompt = Create();
        var later = Apply(prompt, AnswerAt(Start.AddDays(2), Rating.Good));

        Assert.True(prompt.Answer(AnswerAt(Start, Rating.Good), [later], rules, hasLeechTag: false).IsSuccess);

        Assert.Equal([new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 12)], days);
    }

    [Fact]
    public void A_late_answer_gives_the_same_states_as_answering_in_order()
    {
        var prompt = Create();
        Answer[] inOrder =
        [
            AnswerAt(Start, Rating.Good),
            AnswerAt(Start.AddMinutes(5), Rating.Hard),
            AnswerAt(Start.AddMinutes(20), Rating.Good),
            AnswerAt(Start.AddDays(3), Rating.Again),
        ];
        var first = Apply(prompt, inOrder[0]);
        var third = Apply(prompt, inOrder[2]);
        var fourth = Apply(prompt, inOrder[3]);

        var second = Apply(prompt, inOrder[1], third, fourth);

        Assert.Equal(first.StateAfter, second.StateBefore);
        Assert.Equal(second.StateAfter, third.StateBefore);
        Assert.Equal(third.StateAfter, fourth.StateBefore);
        Assert.Equal(prompt.TakeSnapshot(), fourth.StateAfter);
        Assert.Equal(Expected(prompt, PromptState.New, inOrder[..2]), second.StateAfter!.Schedule.ToPromptState());
        Assert.Equal(Expected(prompt, PromptState.New, inOrder[..3]), third.StateAfter!.Schedule.ToPromptState());
        Assert.Equal(Expected(prompt, PromptState.New, inOrder), prompt.Schedule.ToPromptState());
    }

    [Fact]
    public void A_late_first_answer_starts_from_the_new_state()
    {
        var prompt = Create();
        var later = Apply(prompt, AnswerAt(Start.AddMinutes(5), Rating.Good));

        var first = Apply(prompt, AnswerAt(Start, Rating.Again), later);

        Assert.Equal((PromptPhase.New, new NewPosition(7)), (first.StateBefore!.Schedule.State, first.StateBefore.Schedule.NewPosition));
        Assert.Equal(2, prompt.Schedule.Reps.Value);
    }

    [Fact]
    public void A_late_answer_keeps_the_overrides_a_manual_event_set()
    {
        var prompt = Create();
        Apply(prompt, AnswerAt(Start, Rating.Good));
        var buriedUntil = Start.AddDays(1);
        var suspended = Manual(prompt, Start.AddMinutes(30), state => state with
        {
            Overrides = new PromptOverrides { Suspended = true, BuriedUntil = buriedUntil, Flag = PromptFlag.Create(3).Value },
        });

        var late = Apply(prompt, AnswerAt(Start.AddMinutes(10), Rating.Good), suspended);

        Assert.Equal(PromptOverrides.None, late.StateAfter!.Overrides);
        Assert.Equal(late.StateAfter, suspended.StateBefore);
        Assert.Equal(late.StateAfter.Schedule, prompt.Schedule);
        Assert.Equal((true, buriedUntil, 3), (prompt.Overrides.Suspended, prompt.Overrides.BuriedUntil, prompt.Overrides.Flag.Value));
    }

    [Fact]
    public void A_late_answer_before_an_unsuspend_does_not_suspend_again()
    {
        var prompt = Create(InReview);
        var rules = WithThreshold(1);
        var leech = Apply(prompt, rules, AnswerAt(Start.AddDays(10), Rating.Again));
        var unsuspended = Manual(prompt, Start.AddDays(11), state => state with { Overrides = PromptOverrides.None });

        Apply(prompt, rules, AnswerAt(Start.AddDays(9), Rating.Good), leech, unsuspended);

        Assert.True(unsuspended.StateBefore!.Overrides.Suspended);
        Assert.False(prompt.Overrides.Suspended);
    }

    [Fact]
    public void A_late_answer_before_a_set_due_date_keeps_the_date()
    {
        var prompt = Create();
        Apply(prompt, AnswerAt(Start, Rating.Good));
        var due = Calendar.DayStart(new DateOnly(2026, 6, 15));
        var setDue = Reschedule(
            prompt, state => state with { State = PromptPhase.Review, Step = null, DueAt = due, ScheduledDays = 5 }, null);

        var late = Apply(prompt, AnswerAt(Start.AddMinutes(10), Rating.Again), setDue);

        var replayed = late.StateAfter!.Schedule.ToPromptState();
        Assert.Equal(
            replayed with { State = PromptPhase.Review, Step = null, DueAt = due, ScheduledDays = 5 }, prompt.Schedule.ToPromptState());
        Assert.Equal(2, prompt.Schedule.Reps.Value);
    }

    [Fact]
    public void A_late_answer_before_a_forget_leaves_the_prompt_new()
    {
        var prompt = Create(InReview);
        var forget = Reschedule(prompt, _ => PromptState.New, new NewPosition(99));

        var late = Apply(prompt, AnswerAt(Start.AddMinutes(10), Rating.Again), forget);

        Assert.Equal(1, late.StateAfter!.Schedule.Lapses.Value);
        Assert.Equal(PromptState.New, prompt.Schedule.ToPromptState());
        Assert.Equal(new NewPosition(99), prompt.Schedule.NewPosition);
    }

    [Fact]
    public void A_late_answer_before_a_reposition_wins_over_the_position()
    {
        var prompt = Create();
        var reposition = Reschedule(prompt, state => state, new NewPosition(99));

        var late = Apply(prompt, AnswerAt(Start, Rating.Good), reposition);

        Assert.Equal(late.StateAfter!.Schedule, prompt.Schedule);
        Assert.Equal(PromptPhase.Learning, prompt.Schedule.State);
    }

    [Fact]
    public void A_reposition_after_a_forget_still_applies()
    {
        var prompt = Create(InReview);
        var forget = Reschedule(prompt, _ => PromptState.New, new NewPosition(99));
        var reposition = Reschedule(prompt, state => state, new NewPosition(5));

        Apply(prompt, AnswerAt(Start.AddMinutes(10), Rating.Good), forget, reposition);

        Assert.Equal(new NewPosition(5), prompt.Schedule.NewPosition);
    }

    [Theory]
    [InlineData(LeechAction.TagAndSuspend, true)]
    [InlineData(LeechAction.TagOnly, false)]
    public void A_leech_is_suspended_unless_the_preset_only_tags(LeechAction action, bool suspended)
    {
        var prompt = Create(InReview);

        var recorded = Apply(prompt, WithThreshold(1) with { LeechAction = action }, AnswerAt(Start.AddDays(10), Rating.Again));

        Assert.Equal(ReviewReason.Leech, recorded.Reason);
        Assert.Equal(suspended, prompt.Overrides.Suspended);
        Assert.Equal(suspended, recorded.StateAfter!.Overrides.Suspended);
        Assert.False(recorded.StateBefore!.Overrides.Suspended);
    }

    [Fact]
    public void An_answer_that_does_not_add_the_leech_tag_has_no_reason()
    {
        var prompt = Create(InReview);

        var recorded = prompt.Answer(AnswerAt(Start.AddDays(10), Rating.Again), [], WithThreshold(1), hasLeechTag: true).Value;

        Assert.Null(recorded.Reason);
        Assert.True(prompt.Overrides.Suspended);
    }

    [Fact]
    public void A_late_answer_can_turn_a_later_lapse_into_a_leech()
    {
        var prompt = Create(InReview);
        var rules = WithThreshold(2);
        var good = Apply(prompt, rules, AnswerAt(Start.AddDays(10).AddMinutes(10), Rating.Good));
        var lapse = Apply(prompt, rules, AnswerAt(Start.AddDays(30), Rating.Again));
        Assert.False(prompt.Overrides.Suspended);

        var late = Apply(prompt, rules, AnswerAt(Start.AddDays(10), Rating.Again), good, lapse);

        Assert.Equal(2, prompt.Schedule.Lapses.Value);
        Assert.True(prompt.Overrides.Suspended);
        Assert.True(lapse.StateAfter!.Overrides.Suspended);
        Assert.Equal(ReviewReason.Leech, late.Reason);
    }

    [Fact]
    public void A_late_answer_does_not_tag_a_leech_that_was_already_found()
    {
        var prompt = Create(InReview);
        var lapse = Apply(prompt, WithThreshold(1), AnswerAt(Start.AddDays(10), Rating.Again));

        Assert.Null(Apply(prompt, WithThreshold(1), AnswerAt(Start.AddDays(9), Rating.Good), lapse).Reason);
    }

    [Fact]
    public void A_replay_that_fails_partway_changes_nothing()
    {
        var prompt = Create(InReview);
        var lapse = Apply(prompt, AnswerAt(Start.AddDays(10), Rating.Again));
        var relearned = Apply(prompt, AnswerAt(Start.AddDays(10).AddMinutes(10), Rating.Good));
        var before = (prompt.TakeSnapshot(), lapse.StateBefore, lapse.StateAfter, relearned.StateBefore, relearned.StateAfter);
        var refused = Rules with { Options = Options with { MaximumInterval = 40_000, DesiredRetention = 0.01 } };

        var result = prompt.Answer(AnswerAt(Start.AddDays(9), Rating.Again), [lapse, relearned], refused, hasLeechTag: false);

        Assert.Equal(ScheduledDays.OutOfRangeError, result.Error);
        Assert.Equal(before, (prompt.TakeSnapshot(), lapse.StateBefore, lapse.StateAfter, relearned.StateBefore, relearned.StateAfter));
    }

    [Fact]
    public void A_stale_answer_is_recorded_without_changing_the_prompt()
    {
        var prompt = Create();
        var before = prompt.TakeSnapshot();

        var stale = prompt.RecordStale(AnswerAt(Start, Rating.Good, contentVersion: 3));

        Assert.Equal((ReviewKind.Stale, Rating.Good, 3), (stale.Kind, stale.Rating, stale.ContentVersion.Value));
        Assert.Null(stale.StateBefore);
        Assert.Null(stale.StateAfter);
        Assert.Equal(before, prompt.TakeSnapshot());
    }

    [Fact]
    public void Undo_restores_the_schedule_and_the_overrides()
    {
        var prompt = Create(InReview);
        var before = prompt.TakeSnapshot();
        var recorded = Apply(prompt, WithThreshold(1), AnswerAt(Start.AddDays(10), Rating.Again));

        prompt.Undo(recorded);

        Assert.Equal(before, prompt.TakeSnapshot());
    }

    private static ReplayRules WithThreshold(int threshold) => Rules with { Options = Options with { LeechThreshold = threshold } };

    private static ReviewEvent Apply(Prompt prompt, Answer answer, params ReviewEvent[] later) => Apply(prompt, Rules, answer, later);

    private static ReviewEvent Apply(Prompt prompt, ReplayRules rules, Answer answer, params ReviewEvent[] later) =>
        prompt.Answer(answer, later, rules, hasLeechTag: false).Value;

    private static PromptState Expected(Prompt prompt, PromptState start, params Answer[] answers) => answers.Aggregate(
        start,
        (state, answer) => Scheduler.Answer(
            state,
            answer.Rating,
            answer.AnsweredAt,
            Options,
            Calendar,
            DeterministicFuzz.ForPrompt(prompt.Id.Value, state.Reps, DueLoad.None)).State);

    private static ReviewEvent Reschedule(Prompt prompt, Func<PromptState, PromptState> change, NewPosition? position) =>
        Manual(prompt, Start.AddHours(1), state => state with
        {
            Schedule = PromptSchedule.From(change(state.Schedule.ToPromptState()), position).Value,
        });

    private static ReviewEvent Manual(Prompt prompt, DateTimeOffset at, Func<PromptSnapshot, PromptSnapshot> change)
    {
        var before = prompt.TakeSnapshot();
        var manual = new ReviewEvent(ReviewEventId.New())
        {
            UserId = prompt.UserId,
            PromptId = prompt.Id,
            ContentVersion = prompt.ContentVersion,
            Kind = ReviewKind.Manual,
            AnsweredAt = at,
            ReceivedAt = at,
        };
        manual.SetStates(change(before), before);
        prompt.Undo(manual);
        manual.SetStates(before, prompt.TakeSnapshot());

        return manual;
    }

    private static Answer AnswerAt(DateTimeOffset at, Rating rating, int contentVersion = 1) =>
        Answer.Create(Guid.NewGuid(), contentVersion, rating, at, Start.AddDays(60), 1500, "phone").Value;

    private static Prompt Create(PromptState? state = null)
    {
        var content = CardContent.Create(CardType.Basic, new CardFields { Front = "Q", Back = "A" }).Value;
        var card = Card.Create(
            new UserId(Guid.NewGuid()), DeckId.New(), content, [], [], CardSource.Ui, new NewPosition(7), DateTimeOffset.UnixEpoch).Value.Card;
        var html = HtmlFragment.Create("Q", new StubHtmlValidator(true)).Value;
        var prompt = Prompt.Create(card, PromptOrdinal.Create(1).Value, new PromptContent(html, html), new NewPosition(7)).Value;

        return state is null || prompt.Reschedule(state).IsSuccess ? prompt : throw new InvalidOperationException();
    }
}
