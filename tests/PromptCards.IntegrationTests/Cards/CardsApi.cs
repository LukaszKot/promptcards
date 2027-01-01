using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.Data.SqlClient;

using PromptCards.Messaging.UnitTests.TestModules;

namespace PromptCards.IntegrationTests.Cards;

public sealed class CardsApi : IDisposable
{
    private readonly ApiFixture _fixture;
    private readonly TestUser _user;

    private CardsApi(ApiFixture fixture, TestUser user, HttpClient client)
    {
        _fixture = fixture;
        _user = user;
        Client = client;
    }

    public HttpClient Client { get; }

    public Guid DeckId { get; private set; }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static async Task<CardsApi> ForAsync(ApiFixture fixture, TestUser user)
    {
        var api = new CardsApi(fixture, user, await fixture.CreateClientAsync(user));
        (await api.Client.GetAsync("/api/me", Cancellation)).EnsureSuccessStatusCode();
        await TestModuleServices.EventuallyAsync(async () => await api.CountAsync("Decks", "IsDefault = 1") == 1);
        api.DeckId = await api.ScalarAsync<Guid>("SELECT Id FROM learning.Decks WHERE UserId = @user AND IsDefault = 1");

        return api;
    }

    public static string Unique(string text) => $"{text} {Guid.NewGuid():N}";

    public object Card(string type, object fields, params string[] tags) => new { deckId = DeckId, type, fields, tags };

    public async Task<IReadOnlyList<Created>> CreateAsync(params object[] cards)
    {
        var response = await Client.PostAsJsonAsync("/api/cards", new { cards }, Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<CreatedCards>(Cancellation))!.Results;
    }

    public async Task<Created> CreateOneAsync(string type, object fields, params string[] tags)
    {
        var created = Assert.Single(await CreateAsync(Card(type, fields, tags)));
        Assert.Equal("created", created.Status);

        return created;
    }

    public async Task<Card> GetAsync(Guid? id) => (await Client.GetFromJsonAsync<Card>($"/api/cards/{id}", Cancellation))!;

    public Task<HttpResponseMessage> PatchAsync(Guid? id, object changes) => Client.PatchAsJsonAsync($"/api/cards/{id}", changes, Cancellation);

    public async Task<Updated> UpdateAsync(Guid? id, object changes)
    {
        var response = await PatchAsync(id, changes);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<Updated>(Cancellation))!;
    }

    public Task<HttpResponseMessage> PostPreviewAsync(object card) => Client.PostAsJsonAsync("/api/cards/preview", card, Cancellation);

    public async Task<Preview> PreviewAsync(object card)
    {
        var response = await PostPreviewAsync(card);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<Preview>(Cancellation))!;
    }

    public async Task MarkReviewedAsync(Guid? cardId)
    {
        await ExecuteAsync(
            """
            UPDATE learning.Prompts
            SET State = 'Review', NewPosition = NULL, DueAt = '2027-01-12T04:00:00Z', ScheduledDays = 12, Stability = 12.5, Difficulty = 4.25,
                LastReviewedAt = '2026-12-31T12:00:00Z', Reps = 3, Lapses = 1, Suspended = 1, BuriedUntil = '2027-01-01T04:00:00Z', Flag = 2
            WHERE UserId = @user AND CardId = @card
            """,
            ("@card", cardId!));
        await ExecuteAsync(
            """
            INSERT learning.ReviewEvents (Id, UserId, PromptId, ContentVersion, Kind, Rating, AnsweredAt, ReceivedAt)
            SELECT NEWID(), UserId, Id, ContentVersion, 'Learn', 'Good', '2026-12-31T12:00:00Z', '2026-12-31T12:00:00Z'
            FROM learning.Prompts WHERE UserId = @user AND CardId = @card
            """,
            ("@card", cardId!));
    }

    public async Task AssertRefusedAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(code, (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("code").GetString());
    }

    public async Task<IReadOnlyList<(string Action, JsonElement Diff)>> AuditAsync(
        Guid? cardId, int expectedEntries, string entityType = "card")
    {
        await TestModuleServices.EventuallyAsync(async () =>
            await CountAsync("AuditEntries", "EntityId = @id", ("@id", cardId!)) >= expectedEntries);
        var entries = new List<(string, JsonElement)>();
        await using var connection = await OpenAsync();
        await using var command = Command(
            connection,
            "SELECT Action, DiffJson FROM learning.AuditEntries WHERE UserId = @user AND ActorType = 'User' AND EntityType = @type AND EntityId = @id ORDER BY At",
            ("@id", cardId!),
            ("@type", entityType));
        await using var reader = await command.ExecuteReaderAsync(Cancellation);
        while (await reader.ReadAsync(Cancellation))
        {
            entries.Add((reader.GetString(0), JsonDocument.Parse(reader.GetString(1)).RootElement));
        }

        return entries;
    }

    public Task<int> CountEventsAsync(Guid? cardId, string type) =>
        CountAsync("OutboxMessages", "Type = @type AND JSON_VALUE(Payload, '$.cardId') = @id", ("@type", type), ("@id", cardId!.Value.ToString()));

    public Task<int> CountAsync(string table, string condition, params (string Name, object Value)[] parameters) =>
        ScalarAsync<int>($"SELECT COUNT(*) FROM learning.{table} WHERE UserId = @user AND {condition}", parameters);

    public async Task<T> ScalarAsync<T>(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = await OpenAsync();
        await using var command = Command(connection, sql, parameters);

        return (T)(await command.ExecuteScalarAsync(Cancellation))!;
    }

    public async Task ExecuteAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = await OpenAsync();
        await using var command = Command(connection, sql, parameters);
        await command.ExecuteNonQueryAsync(Cancellation);
    }

    public void Dispose() => Client.Dispose();

    private async Task<SqlConnection> OpenAsync()
    {
        var connection = new SqlConnection(_fixture.DatabaseConnectionString);
        await connection.OpenAsync(Cancellation);

        return connection;
    }

    private SqlCommand Command(SqlConnection connection, string sql, params (string Name, object Value)[] parameters)
    {
        var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@user", _user.Id);
        command.Parameters.AddRange(parameters.Select(parameter => new SqlParameter(parameter.Name, parameter.Value)).ToArray());

        return command;
    }

    public sealed record CreatedCards(IReadOnlyList<Created> Results);

    public sealed record Created(string Status, Guid? CardId, IReadOnlyList<PromptReference>? Prompts, Problem? Error);

    public sealed record Updated(
        DateTimeOffset UpdatedAt,
        IReadOnlyList<PromptReference> ResetPrompts,
        IReadOnlyList<PromptReference> CreatedPrompts,
        IReadOnlyList<PromptReference> RemovedPrompts);

    public sealed record Preview(IReadOnlyList<PreviewPrompt> Prompts, IReadOnlyList<int> RemovedOrdinals, Guid? DuplicateOf);

    public sealed record PreviewPrompt(int Ordinal, string Question, string Answer, string Change);

    public sealed record PromptReference(Guid Id, int Ordinal);

    public sealed record Problem(string Code, string Message);
}

public sealed record Card(
    Guid Id,
    Guid DeckId,
    string Type,
    Fields Fields,
    IReadOnlyList<string> Tags,
    string Source,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<CardPrompt> Prompts);

public sealed record Fields(string? Front = null, string? Back = null, string? Text = null, string? Extra = null, bool AddReverse = false);

public sealed record CardPrompt(
    Guid Id,
    int Ordinal,
    int ContentVersion,
    string Question,
    string Answer,
    string State,
    DateTimeOffset? DueAt,
    int ScheduledDays,
    int Reps,
    int Lapses,
    bool Suspended,
    DateTimeOffset? BuriedUntil,
    int Flag);
