using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Learning.Infrastructure.Html;
using PromptCards.Scheduling;
using PromptCards.SharedKernel.Results;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.UnitTests;

public class CardEditTests
{
    private static readonly DateTimeOffset Later = DateTimeOffset.UnixEpoch.AddDays(20);
    private static readonly NewQueue Queue = NewQueue.Around(-4, 9);
    private static readonly MarkdigRenderer Renderer = new();
    private static readonly AngleSharpHtmlValidator Validator = new();

    private static readonly PromptState Reviewed = new(
        PromptPhase.Review, null, DateTimeOffset.UnixEpoch.AddDays(12), 12, new MemoryState(12.5, 4.25), DateTimeOffset.UnixEpoch, 3, 1);

    [Fact]
    public void A_new_card_comes_with_its_prompts_at_one_position()
    {
        var (card, prompts) = Create("{{c1::a}} {{c2::b}}");

        Assert.Equal([1, 2], prompts.Select(prompt => prompt.Ordinal.Value));
        Assert.All(prompts, prompt => Assert.Equal((card.Id, new NewPosition(7)), (prompt.CardId, prompt.Schedule.NewPosition)));
    }

    [Fact]
    public void Changed_prompts_restart_at_the_front_and_added_ones_go_to_the_end()
    {
        var (card, prompts) = Create("{{c1::a}} {{c2::b}} c");

        var edit = Edit(card, prompts, "{{c1::a}} {{c2::b}} {{c3::c}} d").Value;

        Assert.Equal(prompts, edit.Reset);
        Assert.Equal(prompts.Select(prompt => prompt.Id), edit.ResetEvents.Select(reset => reset.PromptId));
        Assert.All(edit.Reset, prompt => Assert.Equal((PromptState.New, new NewPosition(-5)), (prompt.Schedule.ToPromptState(), prompt.Schedule.NewPosition)));
        var created = Assert.Single(edit.Created);
        Assert.Equal((3, new NewPosition(10)), (created.Ordinal.Value, created.Schedule.NewPosition));
        Assert.Empty(edit.Removed);
    }

    [Fact]
    public void Prompts_that_look_the_same_keep_their_schedule_and_get_the_new_HTML()
    {
        var (card, prompts) = Create("{{c1::a}} b");

        var edit = Edit(card, prompts, "{{c1::a}}\nb").Value;

        Assert.Empty(edit.Reset);
        Assert.Empty(edit.ResetEvents);
        Assert.Equal(Reviewed, prompts[0].Schedule.ToPromptState());
        Assert.Contains("\nb", prompts[0].Content.Question.Value);
    }

    [Fact]
    public void Prompts_that_disappear_are_removed()
    {
        var (card, prompts) = Create("{{c1::a}} {{c2::b}}");

        Assert.Equal([prompts[1]], Edit(card, prompts, "{{c1::a}}").Value.Removed);
    }

    [Fact]
    public void Prompts_that_do_not_fit_the_card_refuse_the_edit_and_change_nothing()
    {
        var (card, prompts) = Create("{{c1::a}} {{c2::b}}");

        var edit = Edit(card, [prompts[0]], "{{c1::x}}");

        Assert.Equal(Card.ChangeError, edit.Error);
        Assert.Equal("{{c1::a}} {{c2::b}}", card.Fields.Text);
        Assert.Equal(Reviewed, prompts[0].Schedule.ToPromptState());
    }

    [Fact]
    public void A_card_changed_since_it_was_read_is_refused()
    {
        var (card, _) = Create("{{c1::a}}");

        Assert.True(card.CheckNotChangedSince(null).IsSuccess);
        Assert.True(card.CheckNotChangedSince(card.UpdatedAt).IsSuccess);
        Assert.Equal(Card.ChangeError, card.CheckNotChangedSince(Later).Error);
    }

    [Theory]
    [InlineData(null, null, 0, 1)]
    [InlineData(-4, 9, -5, 10)]
    public void The_new_queue_has_room_before_and_after_its_prompts(int? lowest, int? highest, int front, int end)
    {
        var queue = NewQueue.Around(lowest, highest);

        Assert.Equal((new NewPosition(front), new NewPosition(end)), (queue.Front, queue.End));
    }

    private static (Card Card, IReadOnlyList<Prompt> Prompts) Create(string text)
    {
        var content = Cloze(text);
        var (card, prompts) = Card.Create(
            new UserId(Guid.NewGuid()),
            DeckId.New(),
            content,
            content.Render(Renderer, Validator).Value,
            [],
            CardSource.Ui,
            new NewPosition(7),
            DateTimeOffset.UnixEpoch).Value;

        return (card, prompts);
    }

    private static Result<CardEdit> Edit(Card card, IReadOnlyList<Prompt> prompts, string text)
    {
        Assert.All(prompts, prompt => Assert.True(prompt.Reschedule(Reviewed).IsSuccess));

        return card.Edit(Cloze(text), card.DeckId, [], prompts, Queue, Renderer, Validator, Later);
    }

    private static CardContent Cloze(string text) => CardContent.Create(CardType.Cloze, new CardFields { Text = text }).Value;
}
