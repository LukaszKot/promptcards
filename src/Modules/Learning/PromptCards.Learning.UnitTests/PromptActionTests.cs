using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.Entities;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Scheduling;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.UnitTests;

public class PromptActionTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 10, 12, 0, 0, TimeSpan.Zero);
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
        PromptPhase.Review, null, Now.AddDays(3), 10, new MemoryState(10, 5), Now.AddDays(-7), 3, 1);

    private static readonly PromptState InLearning = new(
        PromptPhase.Learning, 1, Now.AddMinutes(10), 0, new MemoryState(2, 5), Now, 1, 0);

    [Fact]
    public void Suspend_and_unsuspend_change_only_that_flag()
    {
        var prompt = Create(InReview);

        AssertRecorded(prompt, prompt.Suspend, state => state with { Overrides = state.Overrides with { Suspended = true } });
        AssertRecorded(prompt, prompt.Unsuspend, state => state with { Overrides = state.Overrides with { Suspended = false } });
    }

    [Fact]
    public void Bury_and_unbury_change_only_the_end_of_burying()
    {
        var prompt = Create(InReview);
        var until = Now.AddHours(16);

        AssertRecorded(prompt, now => prompt.Bury(until, now), state => state with { Overrides = state.Overrides with { BuriedUntil = until } });
        AssertRecorded(prompt, prompt.Unbury, state => state with { Overrides = state.Overrides with { BuriedUntil = null } });
    }

    [Fact]
    public void A_flag_changes_only_the_flag()
    {
        var prompt = Create(InReview);
        var flag = PromptFlag.Create(3).Value;

        AssertRecorded(prompt, now => prompt.SetFlag(flag, now), state => state with { Overrides = state.Overrides with { Flag = flag } });
    }

    [Fact]
    public void Forget_makes_the_prompt_new_and_keeps_its_overrides()
    {
        var prompt = CreateWithOverrides(InReview);
        var position = new NewPosition(99);

        AssertRecorded(
            prompt,
            now => prompt.Forget(position, now).Value,
            state => state with { Schedule = PromptSchedule.From(PromptState.New, position).Value });
    }

    [Fact]
    public void Reposition_moves_a_new_prompt()
    {
        var prompt = Create();
        var position = new NewPosition(-4);

        AssertRecorded(
            prompt,
            now => prompt.Reposition(position, now).Value,
            state => state with { Schedule = PromptSchedule.From(PromptState.New, position).Value });
    }

    [Fact]
    public void Reposition_leaves_a_prompt_that_is_not_new_alone()
    {
        var prompt = Create(InReview);

        AssertRecorded(prompt, now => prompt.Reposition(new NewPosition(-4), now).Value, state => state);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(3, 13)]
    public void A_review_prompt_gets_the_due_date_and_keeps_its_interval_memory_and_overrides(int days, int dueDay)
    {
        var prompt = CreateWithOverrides(InReview);
        var expected = InReview with { DueAt = Calendar.DayStart(new DateOnly(2026, 6, dueDay)) };

        AssertRecorded(
            prompt,
            now => prompt.SetDue(days, Calendar, now).Value,
            state => state with { Schedule = PromptSchedule.From(expected, null).Value });
    }

    [Theory]
    [InlineData(PromptPhase.Learning, 0, 1)]
    [InlineData(PromptPhase.Relearning, 5, 5)]
    public void A_prompt_in_steps_moves_to_review_with_its_memory(PromptPhase phase, int days, int interval)
    {
        var prompt = Create(InLearning with { State = phase });

        prompt.SetDue(days, Calendar, Now);

        Assert.Equal(
            InLearning with
            {
                State = PromptPhase.Review,
                Step = null,
                DueAt = Calendar.DayStart(new DateOnly(2026, 6, 10 + days)),
                ScheduledDays = interval,
            },
            prompt.Schedule.ToPromptState());
    }

    [Fact]
    public void A_new_prompt_with_a_due_date_starts_with_the_memory_of_a_good_answer()
    {
        var prompt = Create();

        prompt.SetDue(5, Calendar, Now);

        Assert.Equal(
            new PromptState(
                PromptPhase.Review,
                null,
                Calendar.DayStart(new DateOnly(2026, 6, 15)),
                5,
                Fsrs6.InitialState(Rating.Good),
                Now,
                0,
                0),
            prompt.Schedule.ToPromptState());
        Assert.Null(prompt.Schedule.NewPosition);
    }

    [Theory]
    [InlineData(Rating.Again)]
    [InlineData(Rating.Hard)]
    [InlineData(Rating.Good)]
    [InlineData(Rating.Easy)]
    public void A_new_prompt_with_a_due_date_can_be_answered(Rating rating)
    {
        var prompt = Create();
        prompt.SetDue(5, Calendar, Now);

        var recorded = prompt.Answer(AnswerAt(Now.AddDays(5), rating), [], Rules, hasLeechTag: false).Value;

        Assert.Equal(ReviewKind.Review, recorded.Kind);
        Assert.Equal(1, prompt.Schedule.Reps.Value);
    }

    [Fact]
    public void A_late_answer_before_a_forget_and_a_due_date_keeps_the_starting_memory()
    {
        var prompt = Create(InReview);
        var forget = prompt.Forget(new NewPosition(99), Now).Value;
        var setDue = prompt.SetDue(5, Calendar, Now.AddMinutes(1)).Value;
        var scheduled = prompt.Schedule;

        Assert.True(prompt.Answer(AnswerAt(Now.AddHours(-1), Rating.Good), [forget, setDue], Rules, hasLeechTag: false).IsSuccess);

        Assert.Equal(scheduled, prompt.Schedule);
    }

    [Fact]
    public void A_late_answer_before_a_due_date_keeps_the_interval_it_gave()
    {
        var prompt = Create(InReview);
        var setDue = prompt.SetDue(5, Calendar, Now).Value;
        var due = prompt.Schedule.DueAt;

        var late = prompt.Answer(AnswerAt(Now.AddHours(-1), Rating.Good), [setDue], Rules, hasLeechTag: false).Value;

        Assert.NotEqual(InReview.ScheduledDays, late.StateAfter!.Schedule.ScheduledDays.Value);
        Assert.Equal(late.StateAfter.Schedule.ScheduledDays, prompt.Schedule.ScheduledDays);
        Assert.Equal(due, prompt.Schedule.DueAt);
    }

    private static void AssertRecorded(Prompt prompt, Func<DateTimeOffset, ReviewEvent> act, Func<PromptSnapshot, PromptSnapshot> change)
    {
        var (before, version) = (prompt.TakeSnapshot(), prompt.ContentVersion);

        var recorded = act(Now);

        Assert.Equal(change(before), prompt.TakeSnapshot());
        Assert.Equal((before, prompt.TakeSnapshot()), (recorded.StateBefore, recorded.StateAfter));
        Assert.Equal((ReviewKind.Manual, null, null), (recorded.Kind, recorded.Reason, recorded.Rating));
        Assert.Equal((prompt.Id, prompt.UserId, Now, Now), (recorded.PromptId, recorded.UserId, recorded.AnsweredAt, recorded.ReceivedAt));
        Assert.Equal((version, version), (recorded.ContentVersion, prompt.ContentVersion));
    }

    private static Answer AnswerAt(DateTimeOffset at, Rating rating) =>
        Answer.Create(Guid.NewGuid(), 1, rating, at, Now.AddDays(60), 1500, "phone").Value;

    private static Prompt CreateWithOverrides(PromptState state)
    {
        var prompt = Create(state);
        prompt.Suspend(Now);
        prompt.Bury(Now.AddHours(16), Now);
        prompt.SetFlag(PromptFlag.Create(3).Value, Now);

        return prompt;
    }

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
