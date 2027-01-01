using PromptCards.Identity.Domain.ValueObjects;

namespace PromptCards.Identity.UnitTests;

public class IanaTimeZoneTests
{
    [Theory]
    [InlineData("UTC")]
    [InlineData("Europe/Warsaw")]
    [InlineData("America/Argentina/Buenos_Aires")]
    public void A_known_IANA_name_is_accepted(string name)
    {
        var timeZone = IanaTimeZone.Create(name);

        Assert.True(timeZone.IsSuccess);
        Assert.Equal(name, timeZone.Value.Name);
    }

    [Theory]
    [InlineData("Mars/Olympus_Mons")]
    [InlineData("Central European Standard Time")]
    [InlineData("../../etc/passwd")]
    [InlineData("")]
    [InlineData(null)]
    public void Anything_else_is_refused(string? name) =>
        Assert.Equal(IanaTimeZone.UnknownError, IanaTimeZone.Create(name).Error);

    [Fact]
    public void Time_zones_with_the_same_name_are_equal() =>
        Assert.Equal(IanaTimeZone.Utc, IanaTimeZone.Create("UTC").Value);
}
