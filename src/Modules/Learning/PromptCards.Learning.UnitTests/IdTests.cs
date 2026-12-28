using PromptCards.Learning.Domain.ValueObjects;

namespace PromptCards.Learning.UnitTests;

public class IdTests
{
    [Fact]
    public void An_ID_keeps_its_value()
    {
        var value = Guid.NewGuid();

        Assert.Equal(value, DeckId.Create(value).Value.Value);
        Assert.Equal(value, PresetId.Create(value).Value.Value);
        Assert.Equal(value, CardId.Create(value).Value.Value);
        Assert.Equal(value, PromptId.Create(value).Value.Value);
        Assert.Equal(value, ReviewEventId.Create(value).Value.Value);
        Assert.Equal(value, AuditEntryId.Create(value).Value.Value);
        Assert.Equal(value, ClientEventId.Create(value).Value.Value);
        Assert.Equal(value, AuditedEntityId.Create(value).Value.Value);
    }

    [Fact]
    public void An_empty_ID_is_refused()
    {
        Assert.True(DeckId.Create(Guid.Empty).IsFailure);
        Assert.True(PresetId.Create(Guid.Empty).IsFailure);
        Assert.True(CardId.Create(Guid.Empty).IsFailure);
        Assert.True(PromptId.Create(Guid.Empty).IsFailure);
        Assert.True(ReviewEventId.Create(Guid.Empty).IsFailure);
        Assert.True(AuditEntryId.Create(Guid.Empty).IsFailure);
        Assert.True(ClientEventId.Create(Guid.Empty).IsFailure);
        Assert.True(AuditedEntityId.Create(Guid.Empty).IsFailure);
    }
}
