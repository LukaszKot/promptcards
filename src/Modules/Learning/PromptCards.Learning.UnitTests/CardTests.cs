using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.UnitTests;

public class CardTests
{
    [Theory]
    [InlineData("what is DNS?")]
    [InlineData("  What   is\n\tDNS? ")]
    public void First_fields_that_differ_only_in_case_and_whitespace_have_the_same_hash(string front) =>
        Assert.Equal(HashOf(CardType.Basic, "What is DNS?"), HashOf(CardType.Basic, front));

    [Fact]
    public void Different_first_fields_have_different_hashes() =>
        Assert.NotEqual(HashOf(CardType.Basic, "What is DNS?"), HashOf(CardType.Basic, "What is DHCP?"));

    [Fact]
    public void Whitespace_between_words_counts() =>
        Assert.NotEqual(HashOf(CardType.Basic, "now here"), HashOf(CardType.Basic, "nowhere"));

    [Fact]
    public void The_first_field_of_a_cloze_card_is_its_text()
    {
        var fields = new CardFields { Text = "{{c1::Text}}" };

        Assert.Equal(HashOf(CardType.Basic, "{{c1::Text}}"), Create(CardType.Cloze, fields).FirstFieldHash);
    }

    [Fact]
    public void A_tag_is_kept_once_whatever_its_case()
    {
        var card = Create(CardType.Basic, new CardFields { Front = "Q", Back = "A" }, "net", "Net", "dns");

        Assert.Equal(["net", "dns"], card.Tags.Select(tag => tag.Tag.Value));
    }

    private static FirstFieldHash HashOf(CardType type, string front) => Create(type, new CardFields { Front = front, Back = "A" }).FirstFieldHash;

    private static Card Create(CardType type, CardFields fields, params string[] tags) =>
        Card.Create(new UserId(Guid.NewGuid()), DeckId.New(), CardContent.Create(type, fields).Value, tags.Select(tag => Tag.Create(tag).Value), CardSource.Ui, DateTimeOffset.UnixEpoch);
}
