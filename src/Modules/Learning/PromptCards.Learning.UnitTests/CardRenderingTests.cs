using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Learning.Infrastructure.Html;

namespace PromptCards.Learning.UnitTests;

public class CardRenderingTests
{
    private static readonly MarkdigRenderer Renderer = new();
    private static readonly AngleSharpHtmlValidator Validator = new();

    public static TheoryData<string, CardType, CardFields> Cards => new()
    {
        { "basic", CardType.Basic, new CardFields { Front = "What is **DNS**?", Back = "A naming system" } },
        { "basic-extra", CardType.Basic, new CardFields { Front = "Q", Back = "A\n\n---\n\nB", Extra = "See *RFC 1035*" } },
        { "reverse", CardType.BasicReverse, new CardFields { Front = "dog", Back = "pies", Extra = "noun" } },
        { "optional-reverse-off", CardType.BasicOptionalReverse, new CardFields { Front = "dog", Back = "pies" } },
        { "optional-reverse-on", CardType.BasicOptionalReverse, new CardFields { Front = "dog", Back = "pies", AddReverse = true } },
        { "cloze", CardType.Cloze, new CardFields { Text = "{{c1::Paris::city}} is the capital of {{c3::France}}", Extra = "Since {{c2::987}}" } },
        { "cloze-nested", CardType.Cloze, new CardFields { Text = "{{c1::The {{c2::left}} ventricle}} and {{c1,2::both}}" } },
        { "cloze-math", CardType.Cloze, new CardFields { Text = @"$$\frac{{{c1::a}}}{b} = {{c2::\frac{c}{d}}}$$" } },
        { "cloze-code", CardType.Cloze, new CardFields { Text = "```cs\n{{c1::if (x) { y(); }}}\n    z();\n```\n\n{{c2::```\nw\n```}}" } },
        { "cloze-table", CardType.Cloze, new CardFields { Text = "| Port | Use |\n|---|---|\n| {{c1::53}} | {{c2::DNS}} |" } },
    };

    [Theory]
    [MemberData(nameof(Cards))]
    public void A_card_renders_as_in_its_golden_file(string name, CardType type, CardFields fields) =>
        GoldenFile.AssertMatches($"Cards/{name}.html", string.Concat(Render(type, fields).Select(prompt =>
            $"<!-- {prompt.Ordinal.Value} question -->\n{prompt.Content.Question}<!-- {prompt.Ordinal.Value} answer -->\n{prompt.Content.Answer}")));

    [Fact]
    public void Markdown_that_cannot_be_rendered_is_refused()
    {
        var fields = new CardFields { Front = "Q", Back = new string('>', 5000) + "x" };

        Assert.Equal(MarkdigRenderer.TooDeeplyNestedError, CardContent.Create(CardType.Basic, fields).Value.Render(Renderer, Validator).Error);
    }

    [Theory]
    [InlineData("some words", "some \n  words\n")]
    [InlineData("*word*", "_word_")]
    [InlineData("a\n\n- b", "a\n\n\n*   b")]
    public void A_change_nobody_can_see_keeps_the_hash(string before, string after) => Assert.Equal(HashOf(before), HashOf(after));

    [Theory]
    [InlineData("some words", "somewords")]
    [InlineData("word", "*word*")]
    [InlineData("word", "Word")]
    [InlineData("```\nif x:\n  y\n```", "```\nif x:\n    y\n```")]
    [InlineData("```\nx\n```\n\n```\ny z\n```", "```\nx\n```\n\n```\ny  z\n```")]
    public void A_visible_change_changes_the_hash(string before, string after) => Assert.NotEqual(HashOf(before), HashOf(after));

    [Fact]
    public void The_question_and_the_answer_are_hashed_apart()
    {
        var html = new StubHtmlValidator(true);
        PromptContent Content(string question, string answer) => new(HtmlFragment.Create(question, html).Value, HtmlFragment.Create(answer, html).Value);

        Assert.NotEqual(Content("ab", "c").Hash(), Content("a", "bc").Hash());
    }

    [Fact]
    public void The_hash_is_SHA_256_of_both_sides()
    {
        var html = new StubHtmlValidator(true);
        var content = new PromptContent(HtmlFragment.Create("<p>a  b</p>\n", html).Value, HtmlFragment.Create("<pre>a  b\n</pre>\n", html).Value);
        var expected = System.Security.Cryptography.SHA256.HashData("<p>a b</p> \u001F<pre>a  b\n</pre> "u8);

        Assert.Equal(Convert.ToHexString(expected), content.Hash().Value);
    }

    [Fact]
    public void Editing_the_back_changes_both_prompts_of_a_reverse_card()
    {
        var before = Render(CardType.BasicReverse, new CardFields { Front = "Q", Back = "A" });
        var after = Render(CardType.BasicReverse, new CardFields { Front = "Q", Back = "B" });

        Assert.All(before.Zip(after), pair => Assert.NotEqual(pair.First.Content.Hash(), pair.Second.Content.Hash()));
    }

    private static ContentHash HashOf(string front) =>
        Render(CardType.Basic, new CardFields { Front = front, Back = "A" }).Single().Content.Hash();

    private static IReadOnlyList<RenderedPrompt> Render(CardType type, CardFields fields) =>
        CardContent.Create(type, fields).Value.Render(Renderer, Validator).Value;
}
