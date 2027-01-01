using System.Net;
using System.Net.Http.Json;

using PromptCards.IntegrationTests.Cards;
using PromptCards.IntegrationTests.Decks;
using PromptCards.Learning.Contracts;

namespace PromptCards.IntegrationTests.Study;

public sealed class StudyApi : IDisposable
{
    private StudyApi(DecksApi decks) => Decks = decks;

    public DecksApi Decks { get; }

    public CardsApi Cards => Decks.Cards;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static async Task<StudyApi> ForAsync(ApiFixture fixture, TestUser user) => new(await DecksApi.ForAsync(fixture, user));

    public async Task<Guid> CreateDeckAsync(object? options = null) =>
        await Decks.CreateDeckAsync(CardsApi.Unique("Deck"), options is null ? null : await Decks.CreatePresetAsync(options));

    public async Task<IReadOnlyList<Guid>> CreateCardsAsync(Guid deckId, int count, string type = "basic")
    {
        var created = await Cards.CreateAsync(
            [.. Enumerable.Range(0, count).Select(_ => new { deckId, type, fields = new { front = CardsApi.Unique("Q"), back = "A" } })]);

        return [.. created.Select(card => card.CardId!.Value)];
    }

    public Task<HttpResponseMessage> GetAsync(Guid deckId, string days = "") =>
        Decks.Client.GetAsync($"/api/study/pack?deckId={deckId}{days}", Cancellation);

    public async Task<StudyPackDownload> DownloadAsync(Guid deckId, int days = 1)
    {
        var response = await GetAsync(deckId, $"&days={days}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<StudyPackDownload>(Cancellation))!;
    }

    public Task<HttpResponseMessage> PostAnswersAsync(params object[] answers) =>
        Decks.Client.PostAsJsonAsync("/api/study/answers", answers, Cancellation);

    public async Task<IReadOnlyList<AnswerRow>> AnswerAsync(params object[] answers)
    {
        var response = await PostAnswersAsync(answers);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<IReadOnlyList<AnswerRow>>(Cancellation))!;
    }

    public async Task AssertStatusesAsync(string[] expected, params object[] answers) =>
        Assert.Equal(expected, (await AnswerAsync(answers)).Select(answer => answer.Status));

    public Task<HttpResponseMessage> PostUndoAsync(Guid clientEventId) =>
        Decks.Client.PostAsync($"/api/study/answers/{clientEventId}/undo", null, Cancellation);

    public Task UndoAsync(Guid clientEventId) => DecksApi.AssertNoContentAsync(PostUndoAsync(clientEventId));

    public async Task<CardPrompt> GetPromptAsync(Guid cardId, int ordinal = 1) =>
        Assert.Single((await Cards.GetAsync(cardId)).Prompts, prompt => prompt.Ordinal == ordinal);

    public Task ReviewAsync(Guid cardId, DateTimeOffset dueAt, DateTimeOffset reviewedAt, int ordinal = 1) => Cards.ExecuteAsync(
        """
        UPDATE learning.Prompts
        SET State = 'Review', NewPosition = NULL, DueAt = @due, LastReviewedAt = @reviewed, Reps = 3, Stability = 10, Difficulty = 5, ScheduledDays = 10
        WHERE UserId = @user AND CardId = @card AND Ordinal = @ordinal
        """,
        ("@card", cardId),
        ("@due", dueAt),
        ("@reviewed", reviewedAt),
        ("@ordinal", ordinal));

    public Task BuryAsync(Guid cardId, DateTimeOffset until) => Cards.ExecuteAsync(
        "UPDATE learning.Prompts SET BuriedUntil = @until WHERE UserId = @user AND CardId = @card", ("@card", cardId), ("@until", until));

    public void Dispose() => Decks.Dispose();
}

public sealed record AnswerRow(Guid ClientEventId, string Status, PromptOutcomes? NewOutcomes, CardsApi.Problem? Error);
