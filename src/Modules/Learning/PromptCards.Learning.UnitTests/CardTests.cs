using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.Events;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Learning.Infrastructure.Html;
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

        Edit(card, content, card.DeckId, []);

        Assert.Equal(CardType.Cloze, card.Type);
        Assert.Equal(content.Fields, card.Fields);
        Assert.Equal(content.Fields.HashFirstField(CardType.Cloze), card.FirstFieldHash);
        Assert.Equal(Later, card.UpdatedAt);
    }

    [Fact]
    public void The_search_text_holds_every_field_and_follows_edits()
    {
        var card = Create(CardType.Basic, new CardFields { Front = "Q", Back = "A", Extra = "E" });
        Assert.Equal("Q\nA\nE", card.SearchText);

        Edit(card, CardContent.Create(CardType.Cloze, new CardFields { Text = "{{c1::a}}", Extra = " " }).Value, card.DeckId, []);

        Assert.Equal("{{c1::a}}", card.SearchText);
    }

    [Fact]
    public void A_card_deleted_with_its_deck_raises_no_event()
    {
        var card = Create(CardType.Basic, new CardFields { Front = "Q", Back = "A" });
        card.ClearDomainEvents();

        card.DeleteWithDeck(Later);

        Assert.Equal(Later, card.DeletedAt);
        Assert.Empty(card.DomainEvents);
    }

    [Fact]
    public void Replacing_the_tags_adds_and_removes_only_what_differs()
    {
        var card = Create(CardType.Basic, new CardFields { Front = "Q", Back = "A" }, "net", "dns");
        var kept = card.Tags[1];

        card.Organise(card.DeckId, [Tag.Create("DNS").Value, Tag.Create("ip").Value, Tag.Create("IP").Value], Later);

        Assert.Equal(["dns", "ip"], card.Tags.Select(tag => tag.Tag.Value));
        Assert.Same(kept, card.Tags[0]);
        Assert.Equal(Later, card.UpdatedAt);
    }

    [Fact]
    public void A_card_can_be_moved_to_another_deck()
    {
        var card = Create(CardType.Basic, new CardFields { Front = "Q", Back = "A" });
        var deck = DeckId.New();

        card.Organise(deck, [], Later);

        Assert.Equal(deck, card.DeckId);
        Assert.Equal(Later, card.UpdatedAt);
    }

    [Fact]
    public void Setting_what_the_card_already_has_is_not_an_update()
    {
        var fields = new CardFields { Front = "Q", Back = "A" };
        var card = Create(CardType.Basic, fields, "net", "dns");

        Edit(card, CardContent.Create(CardType.Basic, fields with { }).Value, card.DeckId, [Tag.Create("dns").Value, Tag.Create("net").Value]);

        Assert.Equal(DateTimeOffset.UnixEpoch, card.UpdatedAt);
        Assert.IsType<CardCreated>(Assert.Single(card.DomainEvents));
    }

    [Fact]
    public void A_deleted_card_keeps_the_time_it_was_deleted()
    {
        var card = Create(CardType.Basic, new CardFields { Front = "Q", Back = "A" });

        card.Delete(Later);

        Assert.Equal(Later, card.DeletedAt);
    }

    [Fact]
    public void An_edit_raises_one_event_with_the_card_before_and_after()
    {
        var card = Create(CardType.Basic, new CardFields { Front = "Q", Back = "A" }, "net");
        var (oldDeck, newDeck) = (card.DeckId, DeckId.New());
        card.ClearDomainEvents();

        Edit(card, CardContent.Create(CardType.Basic, new CardFields { Front = "Q", Back = "B" }).Value, newDeck, [Tag.Create("dns").Value]);

        var updated = Assert.IsType<CardUpdated>(Assert.Single(card.DomainEvents));
        Assert.Equal((oldDeck, "A", "net"), (updated.Before.DeckId, updated.Before.Fields.Back, Assert.Single(updated.Before.Tags).Value));
        Assert.Equal((newDeck, "B", "dns"), (updated.After.DeckId, updated.After.Fields.Back, Assert.Single(updated.After.Tags).Value));
        Assert.Equal(Later, updated.OccurredAt);
    }

    [Fact]
    public void A_tag_can_be_added_and_removed_on_its_own()
    {
        var card = Create(CardType.Basic, new CardFields { Front = "Q", Back = "A" }, "net");
        card.ClearDomainEvents();

        card.AddTag(Tag.Leech, Later);
        Assert.Equal(["net", "leech"], card.Tags.Select(tag => tag.Tag.Value));

        card.RemoveTag(Tag.Leech, Later);
        Assert.Equal(["net"], card.Tags.Select(tag => tag.Tag.Value));
        Assert.Equal(Later, card.UpdatedAt);
        Assert.Equal(2, card.DomainEvents.OfType<CardUpdated>().Count());
    }

    private static readonly DateTimeOffset Later = DateTimeOffset.UnixEpoch.AddDays(1);

    private static FirstFieldHash HashOf(CardType type, string front) => Create(type, new CardFields { Front = front, Back = "A" }).FirstFieldHash;

    private static void Edit(Card card, CardContent content, DeckId deckId, IEnumerable<Tag> tags)
    {
        var prompts = CardContent.Create(card.Type, card.Fields).Value.Render(Renderer, Validator).Value
            .Select(prompt => Prompt.Create(card, prompt.Ordinal, prompt.Content, new NewPosition(1)).Value)
            .ToList();

        Assert.True(card.Edit(content, deckId, tags, prompts, NewQueue.Around(1, 1), Renderer, Validator, Later).IsSuccess);
    }

    private static readonly MarkdigRenderer Renderer = new();
    private static readonly AngleSharpHtmlValidator Validator = new();

    private static Card Create(CardType type, CardFields fields, params string[] tags) =>
        Card.Create(
            new UserId(Guid.NewGuid()),
            DeckId.New(),
            CardContent.Create(type, fields).Value,
            [],
            tags.Select(tag => Tag.Create(tag).Value),
            CardSource.Ui,
            new NewPosition(1),
            DateTimeOffset.UnixEpoch).Value.Card;
}
