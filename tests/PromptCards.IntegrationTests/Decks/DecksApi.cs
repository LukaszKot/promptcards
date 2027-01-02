using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using PromptCards.IntegrationTests.Cards;

namespace PromptCards.IntegrationTests.Decks;

public sealed class DecksApi : IDisposable
{
    private DecksApi(CardsApi cards) => Cards = cards;

    public CardsApi Cards { get; }

    public HttpClient Client => Cards.Client;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static async Task<DecksApi> ForAsync(ApiFixture fixture, TestUser user) => new(await CardsApi.ForAsync(fixture, user));

    public async Task<IReadOnlyList<PresetRow>> GetPresetsAsync() =>
        (await Client.GetFromJsonAsync<PresetList>("/api/presets", Cancellation))!.Presets;

    public async Task<PresetRow> GetPresetAsync(Guid id) => Assert.Single(await GetPresetsAsync(), preset => preset.Id == id);

    public Task<HttpResponseMessage> PostPresetAsync(object preset) => Client.PostAsJsonAsync("/api/presets", preset, Cancellation);

    public Task<Guid> CreatePresetAsync(object? options = null) =>
        CreatedIdAsync(PostPresetAsync(new { name = CardsApi.Unique("Preset"), options }));

    public Task<HttpResponseMessage> PatchPresetAsync(Guid id, object changes) =>
        Client.PatchAsJsonAsync($"/api/presets/{id}", changes, Cancellation);

    public Task<HttpResponseMessage> DeletePresetAsync(Guid id) => Client.DeleteAsync($"/api/presets/{id}", Cancellation);

    public async Task<IReadOnlyList<DeckRow>> GetDecksAsync() =>
        (await Client.GetFromJsonAsync<DeckList>("/api/decks", Cancellation))!.Decks;

    public async Task<DeckRow> GetDeckAsync(Guid id) => Assert.Single(await GetDecksAsync(), deck => deck.Id == id);

    public Task<HttpResponseMessage> PostDeckAsync(object deck) => Client.PostAsJsonAsync("/api/decks", deck, Cancellation);

    public Task<Guid> CreateDeckAsync(string name, Guid? presetId = null, string? description = null) =>
        CreatedIdAsync(PostDeckAsync(new { name, presetId, description }));

    public Task<HttpResponseMessage> PatchDeckAsync(Guid id, object changes) =>
        Client.PatchAsJsonAsync($"/api/decks/{id}", changes, Cancellation);

    public Task<HttpResponseMessage> DeleteDeckAsync(Guid id) => Client.DeleteAsync($"/api/decks/{id}", Cancellation);

    public Task<HttpResponseMessage> UnburyDeckAsync(Guid id) => Client.PostAsync($"/api/decks/{id}/unbury", null, Cancellation);

    public async Task<Guid> CreateCardAsync(Guid deckId, string type = "basic")
    {
        var created = Assert.Single(await Cards.CreateAsync(
            new { deckId, type, fields = new { front = CardsApi.Unique("Q"), back = "A" } }));
        Assert.Equal("created", created.Status);

        return created.CardId!.Value;
    }

    public Task<IReadOnlyList<(string Action, JsonElement Diff)>> AuditAsync(Guid deckId, int expectedEntries) =>
        Cards.AuditAsync(deckId, expectedEntries, "deck");

    public static async Task AssertNoContentAsync(Task<HttpResponseMessage> response) =>
        Assert.Equal(HttpStatusCode.NoContent, (await response).StatusCode);

    public void Dispose() => Cards.Dispose();

    private static async Task<Guid> CreatedIdAsync(Task<HttpResponseMessage> response)
    {
        Assert.Equal(HttpStatusCode.Created, (await response).StatusCode);

        return (await (await response).Content.ReadFromJsonAsync<CreatedRow>(Cancellation))!.Id;
    }

    private sealed record CreatedRow(Guid Id);

    private sealed record PresetList(IReadOnlyList<PresetRow> Presets);

    private sealed record DeckList(IReadOnlyList<DeckRow> Decks);
}

public sealed record PresetRow(Guid Id, string Name, bool IsDefault, JsonElement Options);

public sealed record DeckRow(
    Guid Id, Guid? ParentId, string Name, string? Description, Guid PresetId, string PresetName, bool IsDefault, Counts Counts);

public sealed record Counts(int New, int Learning, int Due, int Total, int Buried = 0);
