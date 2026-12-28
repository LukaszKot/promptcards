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

    private static Prompt Create()
    {
        var card = Card.Create(
            new UserId(Guid.NewGuid()), DeckId.New(), CardType.Basic, new CardFields { Front = "Q" }, [], CardSource.Ui, DateTimeOffset.UnixEpoch);

        return Prompt.Create(card, PromptOrdinal.Create(1).Value, new PromptContent(HtmlFragment.Create("Q").Value, HtmlFragment.Create("A").Value), new NewPosition(7));
    }
}
