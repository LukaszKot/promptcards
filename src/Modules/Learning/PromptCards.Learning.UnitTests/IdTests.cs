using PromptCards.Learning.Domain;

namespace PromptCards.Learning.UnitTests;

public class IdTests
{
    [Fact]
    public void An_ID_keeps_its_value()
    {
        var value = Guid.NewGuid();

        Assert.Equal(value, DeckId.Create(value).Value.Value);
        Assert.Equal(value, PresetId.Create(value).Value.Value);
    }

    [Fact]
    public void An_empty_ID_is_refused()
    {
        Assert.True(DeckId.Create(Guid.Empty).IsFailure);
        Assert.True(PresetId.Create(Guid.Empty).IsFailure);
    }
}
