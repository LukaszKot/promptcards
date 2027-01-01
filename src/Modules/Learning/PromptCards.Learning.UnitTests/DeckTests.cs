using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.Events;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.UnitTests;

public class DeckTests
{
    private static readonly UserId User = new(Guid.NewGuid());
    private static readonly PresetId Preset = PresetId.New();
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;

    [Fact]
    public void Creating_a_deck_raises_an_event_with_its_content()
    {
        var deck = Create("A", description: "About A");

        var created = Assert.IsType<DeckCreated>(Assert.Single(deck.DomainEvents));
        Assert.Equal(new DeckSnapshot(null, Name("A"), "About A", Preset), created.Deck);
        Assert.Equal(Now, created.OccurredAt);
    }

    [Fact]
    public void Updating_a_deck_raises_an_event_with_what_was_there_before()
    {
        var deck = Create("A");
        var (parent, preset) = (DeckId.New(), PresetId.New());
        deck.ClearDomainEvents();

        deck.Update(new DeckSnapshot(parent, Name("B"), "About B", preset), Now);

        var updated = Assert.IsType<DeckUpdated>(Assert.Single(deck.DomainEvents));
        Assert.Equal(new DeckSnapshot(null, Name("A"), null, Preset), updated.Before);
        Assert.Equal(new DeckSnapshot(parent, Name("B"), "About B", preset), updated.After);
        Assert.Equal((parent, Name("B"), "About B", preset), (deck.ParentId, deck.Name, deck.Description, deck.PresetId));
    }

    [Fact]
    public void An_update_that_changes_nothing_raises_no_event()
    {
        var deck = Create("A");
        deck.ClearDomainEvents();

        deck.Update(new DeckSnapshot(null, Name("A"), " ", Preset), Now);

        Assert.Empty(deck.DomainEvents);
    }

    [Fact]
    public void Deleting_a_deck_raises_an_event_with_the_number_of_its_cards()
    {
        var deck = Create("A");
        deck.ClearDomainEvents();

        deck.Delete(3, Now);

        Assert.Equal(Now, deck.DeletedAt);
        Assert.Equal(3, Assert.IsType<DeckDeleted>(Assert.Single(deck.DomainEvents)).Cards);
    }

    private static DeckName Name(string name) => DeckName.Create(name).Value;

    private static Deck Create(string name, string? description = null) => Deck.Create(User, null, Name(name), Preset, description, Now);
}
