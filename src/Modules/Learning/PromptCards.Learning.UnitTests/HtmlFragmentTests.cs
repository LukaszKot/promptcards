using PromptCards.Learning.Domain.ValueObjects;

namespace PromptCards.Learning.UnitTests;

public class HtmlFragmentTests
{
    [Fact]
    public void HTML_the_validator_accepts_is_kept_as_it_is() =>
        Assert.Equal("<p>Q</p>", HtmlFragment.Create("<p>Q</p>", new StubHtmlValidator(true)).Value.Value);

    [Fact]
    public void HTML_the_validator_rejects_is_refused() =>
        Assert.Equal(HtmlFragment.InvalidError, HtmlFragment.Create("<p>Q</p>", new StubHtmlValidator(false)).Error);
}
