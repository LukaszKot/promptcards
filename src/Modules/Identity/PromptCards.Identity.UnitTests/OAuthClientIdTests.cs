using PromptCards.Identity.Domain.ValueObjects;

namespace PromptCards.Identity.UnitTests;

public class OAuthClientIdTests
{
    [Theory]
    [InlineData("5f0c5c3e-5d0b-4a59-9d6e-0a3f6f0f7c11")]
    [InlineData("https://example.com/client")]
    public void A_registered_ID_or_a_URL_is_accepted(string value) =>
        Assert.Equal(value, OAuthClientId.Create(value).Value.Value);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void An_empty_ID_is_refused(string? value) =>
        Assert.Equal(OAuthClientId.EmptyError, OAuthClientId.Create(value).Error);

    [Fact]
    public void An_ID_that_does_not_fit_the_column_is_refused()
    {
        Assert.True(OAuthClientId.Create(new string('a', OAuthClientId.MaxLength)).IsSuccess);
        Assert.Equal(OAuthClientId.TooLongError, OAuthClientId.Create(new string('a', OAuthClientId.MaxLength + 1)).Error);
    }
}
