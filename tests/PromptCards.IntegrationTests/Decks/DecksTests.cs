using System.Net;
using System.Text.Json;

using PromptCards.IntegrationTests.Cards;

namespace PromptCards.IntegrationTests.Decks;

[Collection(ApiCollection.Name)]
public class DecksTests(ApiFixture fixture)
{
    [Fact]
    public async Task A_path_creates_the_missing_parents_and_reuses_the_rest()
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Annie);
        var root = CardsApi.Unique("Root");
        var presetId = await api.CreatePresetAsync();

        var b = await api.GetDeckAsync(await api.CreateDeckAsync($"{root}::A::B", presetId, "About B"));
        var c = await api.GetDeckAsync(await api.CreateDeckAsync($"{root.ToUpperInvariant()}::a::C"));

        var a = await api.GetDeckAsync(b.ParentId!.Value);
        Assert.Equal(("B", "About B", presetId, false), (b.Name, b.Description, b.PresetId, b.IsDefault));
        Assert.Equal(("A", null, "Default"), (a.Name, a.Description, a.PresetName));
        Assert.Equal((a.Id, "Default"), (c.ParentId, c.PresetName));
        Assert.Equal(root, (await api.GetDeckAsync(a.ParentId!.Value)).Name);
    }

    [Fact]
    public async Task Decks_are_listed_parent_first_and_siblings_by_name()
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Annie);
        var root = CardsApi.Unique("Root");
        await api.CreateDeckAsync($"{root}::b::x");
        await api.CreateDeckAsync($"{root}::A");

        var names = (await api.GetDecksAsync()).Select(deck => deck.Name).SkipWhile(name => name != root).Take(4);

        Assert.Equal([root, "A", "b", "x"], names);
    }

    [Theory]
    [InlineData("", "deck.empty-name")]
    [InlineData("A::", "deck.empty-name")]
    public async Task An_invalid_name_is_refused(string name, string code)
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Annie);

        await api.Cards.AssertRefusedAsync(await api.PostDeckAsync(new { name }), HttpStatusCode.BadRequest, code);
    }

    [Fact]
    public async Task A_name_a_sibling_has_is_refused_until_that_deck_is_in_Trash()
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Annie);
        var (first, second) = (CardsApi.Unique("First"), CardsApi.Unique("Second"));
        var firstId = await api.CreateDeckAsync(first);
        var secondId = await api.CreateDeckAsync(second);

        await api.Cards.AssertRefusedAsync(
            await api.PostDeckAsync(new { name = first.ToUpperInvariant() }), HttpStatusCode.Conflict, "deck.name-taken");
        await api.Cards.AssertRefusedAsync(
            await api.PatchDeckAsync(secondId, new { name = first }), HttpStatusCode.Conflict, "deck.name-taken");
        (await api.DeleteDeckAsync(firstId)).EnsureSuccessStatusCode();
        await DecksApi.AssertNoContentAsync(api.PatchDeckAsync(secondId, new { name = first }));
    }

    [Fact]
    public async Task An_update_changes_only_what_is_sent()
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Annie);
        var root = CardsApi.Unique("Root");
        var id = await api.CreateDeckAsync($"{root}::A", description: "Text");
        var before = await api.GetDeckAsync(id);
        var presetId = await api.CreatePresetAsync();

        await DecksApi.AssertNoContentAsync(api.PatchDeckAsync(id, new { name = "B" }));
        Assert.Equal(before with { Name = "B" }, await api.GetDeckAsync(id));

        await DecksApi.AssertNoContentAsync(api.PatchDeckAsync(id, new { presetId, description = "" }));
        var changed = await api.GetDeckAsync(id);
        Assert.Equal((presetId, null, before.ParentId), (changed.PresetId, changed.Description, changed.ParentId));
    }

    [Fact]
    public async Task A_deck_moves_to_another_parent_or_to_the_top_level()
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Annie);
        var id = await api.CreateDeckAsync($"{CardsApi.Unique("Root")}::{CardsApi.Unique("A")}");
        var other = await api.CreateDeckAsync(CardsApi.Unique("Other"));

        await DecksApi.AssertNoContentAsync(api.PatchDeckAsync(id, new { parentId = other }));
        Assert.Equal(other, (await api.GetDeckAsync(id)).ParentId);

        await DecksApi.AssertNoContentAsync(api.PatchDeckAsync(id, new { parentId = (Guid?)null }));
        Assert.Null((await api.GetDeckAsync(id)).ParentId);
    }

    [Fact]
    public async Task An_impossible_change_is_refused()
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Annie);
        var child = await api.GetDeckAsync(await api.CreateDeckAsync($"{CardsApi.Unique("Root")}::A"));
        var root = child.ParentId!.Value;

        await api.Cards.AssertRefusedAsync(await api.PatchDeckAsync(root, new { parentId = child.Id }), HttpStatusCode.BadRequest, "deck.cycle");
        await api.Cards.AssertRefusedAsync(await api.PatchDeckAsync(root, new { parentId = root }), HttpStatusCode.BadRequest, "deck.cycle");
        await api.Cards.AssertRefusedAsync(await api.PatchDeckAsync(root, new { parentId = Guid.NewGuid() }), HttpStatusCode.BadRequest, "deck.unknown");
        await api.Cards.AssertRefusedAsync(await api.PatchDeckAsync(root, new { presetId = Guid.NewGuid() }), HttpStatusCode.BadRequest, "preset.unknown");
        await api.Cards.AssertRefusedAsync(await api.PatchDeckAsync(root, new { name = "A::B" }), HttpStatusCode.BadRequest, "deck.name-has-separator");
        await api.Cards.AssertRefusedAsync(
            await api.PostDeckAsync(new { name = CardsApi.Unique("New"), presetId = Guid.NewGuid() }), HttpStatusCode.BadRequest, "preset.unknown");
    }

    [Fact]
    public async Task Another_user_s_decks_and_presets_are_out_of_reach()
    {
        using var annie = await DecksApi.ForAsync(fixture, ApiFixture.Annie);
        using var mary = await DecksApi.ForAsync(fixture, ApiFixture.Mary);
        var (deckId, presetId) = (await mary.CreateDeckAsync(CardsApi.Unique("Mary")), await mary.CreatePresetAsync());
        var own = await annie.CreateDeckAsync(CardsApi.Unique("Annie"));

        Assert.DoesNotContain(await annie.GetDecksAsync(), deck => deck.Id == deckId);
        await annie.Cards.AssertRefusedAsync(await annie.PatchDeckAsync(deckId, new { name = "X" }), HttpStatusCode.NotFound, "deck.not-found");
        await annie.Cards.AssertRefusedAsync(await annie.DeleteDeckAsync(deckId), HttpStatusCode.NotFound, "deck.not-found");
        await annie.Cards.AssertRefusedAsync(await annie.PatchDeckAsync(own, new { parentId = deckId }), HttpStatusCode.BadRequest, "deck.unknown");
        await annie.Cards.AssertRefusedAsync(await annie.PatchDeckAsync(own, new { presetId }), HttpStatusCode.BadRequest, "preset.unknown");
    }

    [Fact]
    public async Task Changing_a_deck_never_resets_its_prompts()
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Annie);
        var deckId = await api.CreateDeckAsync(CardsApi.Unique("Deck"));
        var cardId = await api.CreateCardAsync(deckId, "basicReverse");
        await api.Cards.MarkReviewedAsync(cardId);
        var before = await api.Cards.GetAsync(cardId);
        var events = await api.Cards.CountAsync("ReviewEvents", "1 = 1");

        await DecksApi.AssertNoContentAsync(api.PatchDeckAsync(deckId, new
        {
            name = CardsApi.Unique("Renamed"),
            parentId = await api.CreateDeckAsync(CardsApi.Unique("Parent")),
            presetId = await api.CreatePresetAsync(new { desiredRetention = 0.8 }),
            description = "Text",
        }));

        var after = await api.Cards.GetAsync(cardId);
        Assert.Equal(before.Prompts, after.Prompts);
        Assert.Equal(before.UpdatedAt, after.UpdatedAt);
        Assert.Equal(events, await api.Cards.CountAsync("ReviewEvents", "1 = 1"));
    }

    [Fact]
    public async Task Deleting_a_deck_moves_its_subdecks_and_their_cards_to_Trash()
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Annie);
        var child = await api.GetDeckAsync(await api.CreateDeckAsync($"{CardsApi.Unique("Root")}::A"));
        var root = child.ParentId!.Value;
        var other = await api.CreateDeckAsync(CardsApi.Unique("Other"));
        var (inRoot, inChild, inOther) = (await api.CreateCardAsync(root), await api.CreateCardAsync(child.Id), await api.CreateCardAsync(other));
        var alreadyDeleted = await api.CreateCardAsync(child.Id);
        (await api.Client.DeleteAsync($"/api/cards/{alreadyDeleted}", TestContext.Current.CancellationToken)).EnsureSuccessStatusCode();

        var response = await api.DeleteDeckAsync(root);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertJson("""{"decks":2,"cards":2}""", await ReadAsync(response));
        var decks = await api.GetDecksAsync();
        Assert.DoesNotContain(decks, deck => deck.Id == root || deck.Id == child.Id);
        Assert.Contains(decks, deck => deck.Id == other);
        Assert.Equal(2, await api.Cards.CountAsync("Cards", "Id IN (@a, @b) AND DeletedAt IS NOT NULL", ("@a", inRoot), ("@b", inChild)));
        Assert.Equal(inOther, (await api.Cards.GetAsync(inOther)).Id);
        await api.Cards.AssertRefusedAsync(await api.DeleteDeckAsync(root), HttpStatusCode.NotFound, "deck.not-found");
    }

    [Fact]
    public async Task The_default_deck_can_be_renamed_and_moved_but_not_deleted()
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Mary);
        var parent = await api.CreateDeckAsync(CardsApi.Unique("Parent"));
        var id = api.Cards.DeckId;

        await DecksApi.AssertNoContentAsync(api.PatchDeckAsync(id, new { name = "Inbox", parentId = parent }));

        await api.Cards.AssertRefusedAsync(await api.DeleteDeckAsync(id), HttpStatusCode.BadRequest, "deck.default");
        await api.Cards.AssertRefusedAsync(await api.DeleteDeckAsync(parent), HttpStatusCode.BadRequest, "deck.default");
        var deck = await api.GetDeckAsync(id);
        Assert.Equal(("Inbox", true, parent), (deck.Name, deck.IsDefault, deck.ParentId));
        await DecksApi.AssertNoContentAsync(api.PatchDeckAsync(id, new { name = "Default", parentId = (Guid?)null }));
    }

    [Fact]
    public async Task Deleting_a_preset_moves_its_decks_to_Default_even_in_Trash()
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Annie);
        var presetId = await api.CreatePresetAsync();
        var live = await api.CreateDeckAsync(CardsApi.Unique("Live"), presetId);
        var trashed = await api.CreateDeckAsync(CardsApi.Unique("Trashed"), presetId);
        (await api.DeleteDeckAsync(trashed)).EnsureSuccessStatusCode();

        await DecksApi.AssertNoContentAsync(api.DeletePresetAsync(presetId));

        var defaultId = (await api.GetPresetsAsync()).Single(preset => preset.IsDefault).Id;
        Assert.Equal(defaultId, (await api.GetDeckAsync(live)).PresetId);
        Assert.Equal(1, await api.Cards.CountAsync("Decks", "Id = @id AND PresetId = @preset", ("@id", trashed), ("@preset", defaultId)));
        Assert.DoesNotContain(await api.GetPresetsAsync(), preset => preset.Id == presetId);
    }

    [Fact]
    public async Task Every_write_is_audited_once_per_deck_and_never_per_card()
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Annie);
        var root = CardsApi.Unique("Root");
        var child = await api.GetDeckAsync(await api.CreateDeckAsync($"{root}::A", description: "Text"));
        var rootId = child.ParentId!.Value;
        var cardId = await api.CreateCardAsync(child.Id);
        await DecksApi.AssertNoContentAsync(api.PatchDeckAsync(child.Id, new { name = "B", description = "" }));
        await DecksApi.AssertNoContentAsync(api.PatchDeckAsync(child.Id, new { name = "B" }));
        (await api.DeleteDeckAsync(rootId)).EnsureSuccessStatusCode();

        var audit = await api.AuditAsync(child.Id, 3);
        var rootAudit = await api.AuditAsync(rootId, 2);

        Assert.Equal(["create", "update", "delete"], audit.Select(entry => entry.Action));
        AssertJson($$$"""{"after":{"parentId":"{{{rootId}}}","name":"A","description":"Text","presetId":"{{{child.PresetId}}}"}}""", audit[0].Diff);
        AssertJson("""{"before":{"name":"A","description":"Text"},"after":{"name":"B"}}""", audit[1].Diff);
        AssertJson($$$"""{"before":{"parentId":"{{{rootId}}}","name":"B","presetId":"{{{child.PresetId}}}"},"cards":1}""", audit[2].Diff);
        AssertJson($$$"""{"before":{"name":"{{{root}}}","presetId":"{{{child.PresetId}}}"},"cards":0}""", rootAudit[1].Diff);
        Assert.Equal(0, await api.Cards.CountEventsAsync(cardId, "learning.card-deleted"));
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;

    private static void AssertJson(string expected, JsonElement actual) =>
        Assert.True(JsonElement.DeepEquals(JsonDocument.Parse(expected).RootElement, actual), $"Expected {expected}, got {actual}");
}
