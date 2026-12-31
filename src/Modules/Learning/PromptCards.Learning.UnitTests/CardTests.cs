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

    [Fact]
    public void Changing_the_content_updates_the_type_the_fields_and_the_hash()
    {
        var card = Create(CardType.Basic, new CardFields { Front = "Q", Back = "A" });
        var content = CardContent.Create(CardType.Cloze, new CardFields { Text = "{{c1::a}}" }).Value;

        card.ChangeContent(content, Later);

        Assert.Equal(CardType.Cloze, card.Type);
        Assert.Equal(content.Fields, card.Fields);
        Assert.Equal(content.Fields.HashFirstField(CardType.Cloze), card.FirstFieldHash);
        Assert.Equal(Later, card.UpdatedAt);
    }

    [Fact]
    public void Replacing_the_tags_adds_and_removes_only_what_differs()
    {
        var card = Create(CardType.Basic, new CardFields { Front = "Q", Back = "A" }, "net", "dns");
        var kept = card.Tags[1];

        card.ReplaceTags([Tag.Create("DNS").Value, Tag.Create("ip").Value, Tag.Create("IP").Value], Later);

        Assert.Equal(["dns", "ip"], card.Tags.Select(tag => tag.Tag.Value));
        Assert.Same(kept, card.Tags[0]);
        Assert.Equal(Later, card.UpdatedAt);
    }

    [Fact]
    public void A_card_can_be_moved_to_another_deck()
    {
        var card = Create(CardType.Basic, new CardFields { Front = "Q", Back = "A" });
        var deck = DeckId.New();

        card.MoveTo(deck, Later);

        Assert.Equal(deck, card.DeckId);
        Assert.Equal(Later, card.UpdatedAt);
    }

    [Fact]
    public void Setting_what_the_card_already_has_is_not_an_update()
    {
        var fields = new CardFields { Front = "Q", Back = "A" };
        var card = Create(CardType.Basic, fields, "net", "dns");

        card.ChangeContent(CardContent.Create(CardType.Basic, fields with { }).Value, Later);
        card.MoveTo(card.DeckId, Later);
        card.ReplaceTags([Tag.Create("dns").Value, Tag.Create("net").Value], Later);

        Assert.Equal(DateTimeOffset.UnixEpoch, card.UpdatedAt);
    }

    [Fact]
    public void A_deleted_card_keeps_the_time_it_was_deleted()
    {
        var card = Create(CardType.Basic, new CardFields { Front = "Q", Back = "A" });

        card.Delete(Later);

        Assert.Equal(Later, card.DeletedAt);
    }

    private static readonly DateTimeOffset Later = DateTimeOffset.UnixEpoch.AddDays(1);

    private static FirstFieldHash HashOf(CardType type, string front) => Create(type, new CardFields { Front = front, Back = "A" }).FirstFieldHash;

    private static Card Create(CardType type, CardFields fields, params string[] tags) =>
        Card.Create(new UserId(Guid.NewGuid()), DeckId.New(), CardContent.Create(type, fields).Value, tags.Select(tag => Tag.Create(tag).Value), CardSource.Ui, DateTimeOffset.UnixEpoch);
}
