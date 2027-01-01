using PromptCards.Learning.Domain.ValueObjects;

namespace PromptCards.Learning.UnitTests;

public class ActorIdTests
{
    [Theory]
    [InlineData("5f0c5c3e-5d0b-4a59-9d6e-0a3f6f0f7c11")]
    [InlineData("https://example.com/client")]
    public void A_user_or_client_ID_is_accepted(string value) =>
        Assert.Equal(value, ActorId.Create(value).Value.Value);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void An_empty_ID_is_refused(string? value) =>
        Assert.Equal(ActorId.EmptyError, ActorId.Create(value).Error);

    [Fact]
    public void An_ID_that_does_not_fit_the_column_is_refused()
    {
        Assert.True(ActorId.Create(new string('a', ActorId.MaxLength)).IsSuccess);
        Assert.Equal(ActorId.TooLongError, ActorId.Create(new string('a', ActorId.MaxLength + 1)).Error);
    }
}
