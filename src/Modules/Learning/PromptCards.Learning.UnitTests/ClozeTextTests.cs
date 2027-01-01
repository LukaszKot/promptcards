using PromptCards.Learning.Domain.ValueObjects;

namespace PromptCards.Learning.UnitTests;

public class ClozeTextTests
{
    [Theory]
    [InlineData("{{c1::Paris}} is in {{c2::France}}", 1, "«[...]» is in France", "«Paris» is in France")]
    [InlineData("{{c1::Paris}} is in {{c2::France}}", 2, "Paris is in «[...]»", "Paris is in «France»")]
    [InlineData("{{c1::a}} and {{c1::b}}", 1, "«[...]» and «[...]»", "«a» and «b»")]
    [InlineData("{{c1::Paris::city}}", 1, "«[city]»", "«Paris»")]
    [InlineData("{{c1::Paris::}}", 1, "«[...]»", "«Paris»")]
    [InlineData("{{c1::std::vector}}", 1, "«[vector]»", "«std»")]
    [InlineData("{{c1::a::b::c}}", 1, "«[b::c]»", "«a»")]
    [InlineData("{{c1,2::x}} {{c2::y}}", 1, "«[...]» y", "«x» y")]
    [InlineData("{{c1,2::x}} {{c2::y}}", 2, "«[...]» «[...]»", "«x» «y»")]
    public void A_prompt_hides_its_own_deletions_and_shows_the_others(string text, int ordinal, string question, string answer) =>
        AssertPrompt(text, ordinal, question, answer);

    [Theory]
    [InlineData("{{c1::a {{c2::b}} c}}", 1, "«[...]»", "«a b c»")]
    [InlineData("{{c1::a {{c2::b}} c}}", 2, "a «[...]» c", "a «b» c")]
    [InlineData("{{c1::a {{c1::b}} c}}", 1, "«[...]»", "«a «b» c»")]
    [InlineData("{{c1::{{c2::x}}}}", 1, "«[...]»", "«x»")]
    [InlineData("{{c1::{{c2::x}}}}", 2, "«[...]»", "«x»")]
    [InlineData("{{c1::a {{c2::b::inner}}::outer}}", 1, "«[outer]»", "«a b»")]
    [InlineData("{{c1::a {{c2::b::inner}}::outer}}", 2, "a «[inner]»", "a «b»")]
    public void Deletions_can_be_nested(string text, int ordinal, string question, string answer) =>
        AssertPrompt(text, ordinal, question, answer);

    [Theory]
    [InlineData(@"${{c1::\frac{a}{b}}}$", "$«[...]»$", @"$«\frac{a}{b}»$")]
    [InlineData(@"$\frac{{{c1::a}}}{b}$", @"$\frac{«[...]»}{b}$", @"$\frac{«a»}{b}$")]
    [InlineData(@"{{c1::\{1, 2\}}}", "«[...]»", @"«\{1, 2\}»")]
    [InlineData("{{c1::a}b}}", "«[...]»", "«a}b»")]
    [InlineData("{{c1::x::{a::b}}}", "«[{a::b}]»", "«x»")]
    [InlineData("{{x}} {{c1::a}} }}", "{{x}} «[...]» }}", "{{x}} «a» }}")]
    public void Braces_inside_a_deletion_are_paired(string text, string question, string answer) =>
        AssertPrompt(text, 1, question, answer);

    [Theory]
    [InlineData("{{c1::a\nb}}", "a\nb")]
    [InlineData("{{c1::a\r\nb}} {{c1::c}}", "a\r\nb «c»")]
    public void Text_that_spans_lines_is_revealed_without_markers(string text, string answer) =>
        Assert.Equal(answer, Show(ClozeText.Parse(text).Value.ToAnswer(Ordinal(1))));

    [Fact]
    public void There_is_one_prompt_per_distinct_number_in_order() =>
        Assert.Equal([1, 3, 50], ClozeText.Parse("{{c50::a}} {{c3::b}} {{c1,3::c}}").Value.Ordinals.Select(ordinal => ordinal.Value));

    [Theory]
    [InlineData("")]
    [InlineData("No deletion")]
    [InlineData("{{c::x}} {{c1:x}} {c1::x} {{C1::x}}")]
    public void Text_without_a_deletion_is_refused(string text) => Assert.Equal(ClozeText.NoDeletionError, ClozeText.Parse(text).Error);

    [Theory]
    [InlineData("{{c1::a")]
    [InlineData("{{c1::a}")]
    [InlineData("{{c1::a}} {{c2::b")]
    [InlineData("{{c1::if (x) {}}")]
    [InlineData("{{c1::a {{c2::b}}")]
    public void An_unclosed_deletion_is_refused(string text) => Assert.Equal(ClozeText.UnclosedError, ClozeText.Parse(text).Error);

    [Theory]
    [InlineData("{{c1::}}")]
    [InlineData("{{c1:: \n }}")]
    [InlineData("{{c1::::hint}}")]
    [InlineData("{{c2::a {{c1::}}}}")]
    public void An_empty_deletion_is_refused(string text) => Assert.Equal(ClozeText.EmptyError, ClozeText.Parse(text).Error);

    [Theory]
    [InlineData("{{c0::a}}")]
    [InlineData("{{c51::a}}")]
    [InlineData("{{c1,51::a}}")]
    [InlineData("{{c99999999999999999999::a}}")]
    public void A_number_outside_1_to_50_is_refused(string text) => Assert.Equal(ClozeText.NumberOutOfRangeError, ClozeText.Parse(text).Error);

    [Fact]
    public void Deep_nesting_is_parsed()
    {
        var text = string.Concat(Enumerable.Repeat("{{c1::", 8000)) + "x" + string.Concat(Enumerable.Repeat("}}", 8000));

        Assert.Equal("«[...]»", Show(ClozeText.Parse(text).Value.ToQuestion(Ordinal(1))));
    }

    private static void AssertPrompt(string text, int ordinal, string question, string answer)
    {
        var cloze = ClozeText.Parse(text).Value;

        Assert.Equal(question, Show(cloze.ToQuestion(Ordinal(ordinal))));
        Assert.Equal(answer, Show(cloze.ToAnswer(Ordinal(ordinal))));
    }

    private static PromptOrdinal Ordinal(int value) => PromptOrdinal.Create(value).Value;

    private static string Show(string markdown) => markdown.Replace(ClozeText.StartMarker, "«").Replace(ClozeText.EndMarker, "»").Replace("«»", "");
}
