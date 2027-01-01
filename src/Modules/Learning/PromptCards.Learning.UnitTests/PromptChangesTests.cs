using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Learning.Infrastructure.Html;

namespace PromptCards.Learning.UnitTests;

public class PromptChangesTests
{
    private static readonly CardFields Fields = new() { Front = "Q", Back = "A" };

    [Fact]
    public void Every_prompt_of_a_new_card_is_created() =>
        AssertChanges(PromptChanges.ForNew(Content(CardType.BasicReverse, Fields), new MarkdigRenderer(), new AngleSharpHtmlValidator()).Value, created: [1, 2]);

    [Fact]
    public void The_same_content_changes_nothing() =>
        AssertChanges(Between(CardType.Basic, Fields, CardType.Basic, Fields), unchanged: [1]);

    [Fact]
    public void An_invisible_edit_resets_nothing_but_has_the_new_HTML()
    {
        var changes = Between(CardType.Basic, Fields with { Front = "a b" }, CardType.Basic, Fields with { Front = "a\nb" });

        AssertChanges(changes, unchanged: [1]);
        Assert.Contains("a\nb", changes.Unchanged.Single().Content.Question.Value);
    }

    [Fact]
    public void Editing_the_back_of_a_reverse_card_resets_both_prompts() =>
        AssertChanges(Between(CardType.BasicReverse, Fields, CardType.BasicReverse, Fields with { Back = "B" }), reset: [1, 2]);

    [Fact]
    public void Switching_on_AddReverse_creates_the_reverse_prompt_only() =>
        AssertChanges(
            Between(CardType.BasicOptionalReverse, Fields, CardType.BasicOptionalReverse, Fields with { AddReverse = true }),
            unchanged: [1],
            created: [2]);

    [Fact]
    public void Adding_a_cloze_number_resets_the_others_and_creates_one() =>
        AssertChanges(BetweenClozes("{{c1::a}} {{c2::b}} c", "{{c1::a}} {{c2::b}} {{c3::c}} d"), reset: [1, 2], created: [3]);

    [Fact]
    public void Wrapping_text_in_a_new_cloze_number_leaves_the_others_alone() =>
        AssertChanges(BetweenClozes("{{c1::a}} b", "{{c1::a}} {{c2::b}}"), unchanged: [1], created: [2]);

    [Fact]
    public void Removing_a_cloze_number_removes_its_prompt() =>
        AssertChanges(BetweenClozes("{{c1::a}} {{c2::b}}", "{{c1::a}}"), reset: [1], removed: [2]);

    [Fact]
    public void Changing_the_type_compares_prompts_by_ordinal()
    {
        AssertChanges(Between(CardType.Basic, Fields, CardType.BasicReverse, Fields), unchanged: [1], created: [2]);
        AssertChanges(
            Between(CardType.Cloze, new CardFields { Text = "{{c2::a}} {{c3::b}}" }, CardType.BasicReverse, Fields),
            reset: [2],
            created: [1],
            removed: [3]);
    }

    private static PromptChanges BetweenClozes(string before, string after) =>
        Between(CardType.Cloze, new CardFields { Text = before }, CardType.Cloze, new CardFields { Text = after });

    private static PromptChanges Between(CardType oldType, CardFields before, CardType newType, CardFields after) =>
        PromptChanges.Between(Content(oldType, before), Content(newType, after), new MarkdigRenderer(), new AngleSharpHtmlValidator()).Value;

    private static CardContent Content(CardType type, CardFields fields) => CardContent.Create(type, fields).Value;

    private static void AssertChanges(
        PromptChanges changes, int[]? reset = null, int[]? unchanged = null, int[]? created = null, int[]? removed = null)
    {
        Assert.Equal(reset ?? [], changes.Reset.Select(prompt => prompt.Ordinal.Value));
        Assert.Equal(unchanged ?? [], changes.Unchanged.Select(prompt => prompt.Ordinal.Value));
        Assert.Equal(created ?? [], changes.Created.Select(prompt => prompt.Ordinal.Value));
        Assert.Equal(removed ?? [], changes.Removed.Select(ordinal => ordinal.Value));
    }
}
