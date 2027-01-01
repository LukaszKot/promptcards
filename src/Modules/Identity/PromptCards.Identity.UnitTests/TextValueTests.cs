using PromptCards.Identity.Domain.ValueObjects;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Identity.UnitTests;

public class TextValueTests
{
    [Fact]
    public void A_display_name_must_have_text_that_fits_its_column() =>
        AssertRules(DisplayName.Create, value => value.Value, DisplayName.MaxLength, DisplayName.EmptyError, DisplayName.TooLongError);

    [Fact]
    public void An_MCP_client_name_must_have_text_that_fits_its_column() =>
        AssertRules(McpClientName.Create, value => value.Value, McpClientName.MaxLength, McpClientName.EmptyError, McpClientName.TooLongError);

    private static void AssertRules<T>(
        Func<string?, Result<T>> create, Func<T, string> valueOf, int maxLength, Error empty, Error tooLong)
    {
        var longest = new string('a', maxLength);

        Assert.Equal(longest, valueOf(create(longest).Value));
        Assert.Equal(tooLong, create(longest + 'a').Error);
        Assert.All(new[] { null, "", "  " }, value => Assert.Equal(empty, create(value).Error));
    }
}
