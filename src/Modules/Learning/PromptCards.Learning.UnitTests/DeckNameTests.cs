using PromptCards.Learning.Domain.ValueObjects;

namespace PromptCards.Learning.UnitTests;

public class DeckNameTests
{
    [Fact]
    public void Whitespace_around_a_deck_name_is_dropped() => Assert.Equal("Net work", DeckName.Create(" Net work\t").Value.Value);

    [Fact]
    public void A_deck_name_cannot_hold_the_path_separator() =>
        Assert.Equal(DeckName.SeparatorError, DeckName.Create("A::B").Error);

    [Theory]
    [InlineData("A", "A")]
    [InlineData("A::B", "A|B")]
    [InlineData(" A :: B:C ", "A|B:C")]
    public void A_path_is_split_into_names(string path, string names) =>
        Assert.Equal(names.Split('|'), DeckPath.Create(path).Value.Names.Select(name => name.Value));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("::A")]
    [InlineData("A::")]
    [InlineData("A:: ::B")]
    public void A_path_with_an_empty_name_is_refused(string? path) =>
        Assert.Equal(DeckName.EmptyError, DeckPath.Create(path).Error);
}
