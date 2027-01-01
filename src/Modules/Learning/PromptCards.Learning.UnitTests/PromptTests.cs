using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Scheduling;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.UnitTests;

public class PromptTests
{
    private static readonly PromptState Reviewed = new(
        PromptPhase.Review,
        null,
        DateTimeOffset.UnixEpoch.AddDays(12),
        12,
        new MemoryState(12.5, 4.25),
        DateTimeOffset.UnixEpoch,
        3,
        1);

    [Fact]
    public void A_new_prompt_has_the_scheduler_s_new_state()
    {
        var prompt = Create();

        Assert.Equal(PromptState.New, prompt.Schedule.ToPromptState());
        Assert.Equal(ContentVersion.First, prompt.ContentVersion);
        Assert.Equal(PromptOverrides.None, prompt.Overrides);
        Assert.Equal(new NewPosition(7), prompt.Schedule.NewPosition);
    }

    [Fact]
    public void A_scheduled_state_comes_back_unchanged()
    {
        var prompt = Create();

        prompt.Reschedule(Reviewed);

        Assert.Equal(Reviewed, prompt.Schedule.ToPromptState());
    }

    [Fact]
    public void A_prompt_that_is_no_longer_new_has_no_new_position()
    {
        var prompt = Create();

        prompt.Reschedule(Reviewed);

        Assert.Null(prompt.Schedule.NewPosition);
    }

    [Fact]
    public void A_snapshot_keeps_the_state_from_when_it_was_taken()
    {
        var prompt = Create();
        var before = prompt.TakeSnapshot();

        prompt.Reschedule(Reviewed);
        var after = prompt.TakeSnapshot();

        Assert.Equal(PromptPhase.New, before.Schedule.State);
        Assert.Equal(new NewPosition(7), before.Schedule.NewPosition);
        Assert.Equal(PromptPhase.Review, after.Schedule.State);
        Assert.Equal(PromptMemory.Create(12.5, 4.25).Value, after.Schedule.Memory);
    }

    [Fact]
    public void A_state_with_an_invalid_value_is_refused_and_changes_nothing()
    {
        var prompt = Create();
        var before = prompt.Schedule;

        Assert.Equal(StepIndex.NegativeError, prompt.Reschedule(Reviewed with { Step = -1 }).Error);
        Assert.Equal(ScheduledDays.OutOfRangeError, prompt.Reschedule(Reviewed with { ScheduledDays = -1 }).Error);
        Assert.Equal(PromptMemory.StabilityOutOfRangeError, prompt.Reschedule(Reviewed with { Memory = new MemoryState(0, 5) }).Error);
        Assert.Equal(ReviewCount.NegativeError, prompt.Reschedule(Reviewed with { Reps = -1 }).Error);
        Assert.Equal(LapseCount.NegativeError, prompt.Reschedule(Reviewed with { Lapses = -1 }).Error);
        Assert.Same(before, prompt.Schedule);
    }

    [Fact]
    public void Every_invalid_value_in_a_state_is_reported()
    {
        var error = Create().Reschedule(Reviewed with { Reps = -1, Lapses = -1 }).Error;

        Assert.Contains(ReviewCount.NegativeError.Message, error.Message);
        Assert.Contains(LapseCount.NegativeError.Message, error.Message);
    }

    [Fact]
    public void A_reset_starts_a_new_version_at_the_given_position()
    {
        var prompt = Create();
        prompt.Reschedule(Reviewed);

        var reset = prompt.Reset(NewContent, new NewPosition(-3), DateTimeOffset.UnixEpoch.AddDays(20));

        Assert.True(reset.IsSuccess);
        Assert.Equal(PromptState.New, prompt.Schedule.ToPromptState());
        Assert.Equal(new NewPosition(-3), prompt.Schedule.NewPosition);
        Assert.Equal(2, prompt.ContentVersion.Value);
        Assert.Equal(NewContent, prompt.Content);
    }

    [Fact]
    public void A_reset_is_recorded_as_the_first_event_of_the_new_version()
    {
        var prompt = Create();
        prompt.Reschedule(Reviewed);
        var before = prompt.TakeSnapshot();
        var now = DateTimeOffset.UnixEpoch.AddDays(20);

        var reset = prompt.Reset(NewContent, new NewPosition(-3), now).Value;

        Assert.Equal(prompt.Id, reset.PromptId);
        Assert.Equal(prompt.UserId, reset.UserId);
        Assert.Equal(prompt.ContentVersion, reset.ContentVersion);
        Assert.Equal(ReviewKind.Reset, reset.Kind);
        Assert.Equal("content-edit", reset.Reason!.Value);
        Assert.Null(reset.Rating);
        Assert.Equal(now, reset.AnsweredAt);
        Assert.Equal(now, reset.ReceivedAt);
        Assert.Equal(before, reset.StateBefore);
        Assert.Equal(prompt.TakeSnapshot(), reset.StateAfter);
    }

    [Fact]
    public void Refreshing_the_HTML_keeps_the_schedule_and_the_version()
    {
        var prompt = Create();
        prompt.Reschedule(Reviewed);

        prompt.Refresh(NewContent);

        Assert.Equal(NewContent, prompt.Content);
        Assert.Equal(Reviewed, prompt.Schedule.ToPromptState());
        Assert.Equal(ContentVersion.First, prompt.ContentVersion);
    }

    private static PromptContent NewContent { get; } = new(
        HtmlFragment.Create("New Q", new StubHtmlValidator(true)).Value,
        HtmlFragment.Create("New A", new StubHtmlValidator(true)).Value);

    private static Prompt Create()
    {
        var fields = CardContent.Create(CardType.Basic, new CardFields { Front = "Q", Back = "A" }).Value;
        var card = Card.Create(new UserId(Guid.NewGuid()), DeckId.New(), fields, [], [], CardSource.Ui, new NewPosition(7), DateTimeOffset.UnixEpoch).Value.Card;

        var html = new StubHtmlValidator(true);
        var content = new PromptContent(HtmlFragment.Create("Q", html).Value, HtmlFragment.Create("A", html).Value);

        return Prompt.Create(card, PromptOrdinal.Create(1).Value, content, new NewPosition(7)).Value;
    }
}
