using System.Net;
using System.Net.Http.Json;

using PromptCards.IntegrationTests.Decks;
using PromptCards.Learning.Contracts;

namespace PromptCards.IntegrationTests.Cards;

public sealed class SearchApi : IDisposable
{
    private readonly Dictionary<Guid, string> _names = [];

    private SearchApi(DecksApi decks, string deck, Guid deckId) => (Decks, Deck, DeckId) = (decks, deck, deckId);

    public DecksApi Decks { get; }

    public CardsApi Cards => Decks.Cards;

    public string Deck { get; }

    public Guid DeckId { get; }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static async Task<SearchApi> ForAsync(ApiFixture fixture, TestUser user)
    {
        var decks = await DecksApi.ForAsync(fixture, user);
        var deck = CardsApi.Unique("Search deck");

        return new SearchApi(decks, deck, await decks.CreateDeckAsync(deck));
    }

    public Task<Guid> AddTaggedAsync(string name, params string[] tags) => AddAsync(name, "basic", tags: tags);

    public async Task<Guid> AddAsync(
        string name, string type = "basic", string front = "Q", string back = "A", string? extra = null, Guid? deckId = null, string[]? tags = null)
    {
        object fields = type == "cloze" ? new { text = CardsApi.Unique($"{{{{c1::{front}}}}}"), extra } : new { front = CardsApi.Unique(front), back, extra };
        var created = Assert.Single(await Cards.CreateAsync(new { deckId = deckId ?? DeckId, type, fields, tags = tags ?? [] }));
        Assert.Equal("created", created.Status);
        _names.Add(created.CardId!.Value, name);

        return created.CardId.Value;
    }

    public Task SetPromptAsync(Guid cardId, string changes, int ordinal = 1, params (string Name, object Value)[] parameters) => Cards.ExecuteAsync(
        $"UPDATE learning.Prompts SET {changes} WHERE UserId = @user AND CardId = @card AND Ordinal = @ordinal",
        [("@card", cardId), ("@ordinal", ordinal), .. parameters]);

    public Task ScheduleAsync(Guid cardId, string state, DateTimeOffset dueAt, DateTimeOffset? reviewedAt = null, int ordinal = 1) => SetPromptAsync(
        cardId,
        """
        State = @state, NewPosition = NULL, DueAt = @due, LastReviewedAt = @reviewed, Reps = 3, Stability = 10, Difficulty = 5,
        Step = IIF(@state = 'Review', NULL, 0), ScheduledDays = IIF(@state = 'Review', 10, 0)
        """,
        ordinal,
        ("@state", state),
        ("@due", dueAt),
        ("@reviewed", reviewedAt ?? dueAt.AddDays(-10)));

    public Task SetCardAsync(Guid cardId, string changes, params (string Name, object Value)[] parameters) => Cards.ExecuteAsync(
        $"UPDATE learning.Cards SET {changes} WHERE UserId = @user AND Id = @card", [("@card", cardId), .. parameters]);

    public Task<HttpResponseMessage> GetAsync(string query, string options = "") =>
        Decks.Client.GetAsync($"/api/cards?q={Uri.EscapeDataString(query)}{options}", Cancellation);

    public async Task<SearchCardsResult> SearchAsync(string query, string options = "")
    {
        var response = await GetAsync($"deck:\"{Deck}\" ({query})", options);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Cancellation));

        return (await response.Content.ReadFromJsonAsync<SearchCardsResult>(Cancellation))!;
    }

    public async Task AssertFoundAsync(string query, params string[] names) =>
        Assert.Equal(names.Order(), (await SearchAsync(query)).Items.Select(NameOf).Order());

    public async Task<IReadOnlyList<string>> ReadAllPagesAsync(string options, int limit)
    {
        var (found, cursor) = (new List<string>(), (string?)null);
        do
        {
            var page = await SearchAsync($"deck:\"{Deck}\"", $"{options}&limit={limit}{(cursor is null ? "" : $"&cursor={cursor}")}");
            Assert.InRange(page.Items.Count, 1, limit);
            found.AddRange(page.Items.Select(item => options.Contains("mode=prompts", StringComparison.Ordinal)
                ? $"{NameOf(item)}{Assert.Single(item.Prompts).Ordinal}"
                : NameOf(item)));
            cursor = page.NextCursor;
        }
        while (cursor is not null);

        return found;
    }

    public string NameOf(FoundCard card) => _names[card.Id];

    public void Dispose() => Decks.Dispose();
}
