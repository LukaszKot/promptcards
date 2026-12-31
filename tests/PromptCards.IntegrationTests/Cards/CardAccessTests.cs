using System.Net;
using System.Text.Json;

namespace PromptCards.IntegrationTests.Cards;

[Collection(ApiCollection.Name)]
public class CardAccessTests(ApiFixture fixture)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_deleted_card_goes_to_Trash_with_its_prompts()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var card = await api.CreateOneAsync("basic", new { front = CardsApi.Unique("Q"), back = "A" });

        var response = await api.Client.DeleteAsync($"/api/cards/{card.CardId}", Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(1, await api.CountAsync("Cards", "Id = @id AND DeletedAt IS NOT NULL", ("@id", card.CardId!)));
        Assert.Equal(1, await api.CountAsync("Prompts", "CardId = @id", ("@id", card.CardId!)));
        await api.AssertRefusedAsync(await api.Client.GetAsync($"/api/cards/{card.CardId}", Cancellation), HttpStatusCode.NotFound, "card.not-found");
        await api.AssertRefusedAsync(await api.Client.DeleteAsync($"/api/cards/{card.CardId}", Cancellation), HttpStatusCode.NotFound, "card.not-found");
    }

    [Fact]
    public async Task Another_user_s_card_is_not_found()
    {
        using var annie = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        using var mary = await CardsApi.ForAsync(fixture, ApiFixture.Mary);
        var card = await mary.CreateOneAsync("basic", new { front = CardsApi.Unique("Q"), back = "A" });

        await annie.AssertRefusedAsync(await annie.Client.GetAsync($"/api/cards/{card.CardId}", Cancellation), HttpStatusCode.NotFound, "card.not-found");
        await annie.AssertRefusedAsync(await annie.Client.DeleteAsync($"/api/cards/{card.CardId}", Cancellation), HttpStatusCode.NotFound, "card.not-found");
        await annie.AssertRefusedAsync(await annie.PatchAsync(card.CardId, new { tags = new[] { "x" } }), HttpStatusCode.NotFound, "card.not-found");
        await annie.AssertRefusedAsync(
            await annie.PostPreviewAsync(new { cardId = card.CardId, type = "basic", fields = new { front = "Q", back = "A" } }),
            HttpStatusCode.NotFound,
            "card.not-found");
        Assert.Equal(card.CardId, (await mary.GetAsync(card.CardId)).Id);
    }

    [Fact]
    public async Task Creating_and_deleting_a_card_are_audited()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var front = CardsApi.Unique("Q");
        var card = await api.CreateOneAsync("basic", new { front, back = "A" }, "net", "dns");
        (await api.Client.DeleteAsync($"/api/cards/{card.CardId}", Cancellation)).EnsureSuccessStatusCode();

        var audit = await api.AuditAsync(card.CardId);

        var content = $$"""{"deckId":"{{api.DeckId}}","type":"basic","front":"{{front}}","back":"A","tags":["dns","net"]}""";
        Assert.Equal(["create", "delete"], audit.Select(entry => entry.Action));
        AssertJson($$"""{"after":{{content}}}""", audit[0].Diff);
        AssertJson($$"""{"before":{{content}}}""", audit[1].Diff);
    }

    [Fact]
    public async Task An_update_is_audited_with_only_what_changed()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var front = CardsApi.Unique("Q");
        var card = await api.CreateOneAsync("basic", new { front, back = "A", extra = "E" }, "net");

        await api.UpdateAsync(card.CardId, new { fields = new { front, back = "B" }, tags = new[] { "net", "dns" } });

        var audit = await api.AuditAsync(card.CardId);
        Assert.Equal(["create", "update"], audit.Select(entry => entry.Action));
        AssertJson("""{"before":{"back":"A","extra":"E","tags":["net"]},"after":{"back":"B","tags":["dns","net"]}}""", audit[1].Diff);
    }

    private static void AssertJson(string expected, JsonElement actual) =>
        Assert.True(JsonElement.DeepEquals(JsonDocument.Parse(expected).RootElement, actual), actual.GetRawText());
}
