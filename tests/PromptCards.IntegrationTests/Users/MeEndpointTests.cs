using System.Net;
using System.Net.Http.Json;

using Microsoft.Data.SqlClient;

using PromptCards.Messaging.Tests.TestModules;

namespace PromptCards.IntegrationTests.Users;

[Collection(ApiCollection.Name)]
public class MeEndpointTests(ApiFixture fixture)
{
    [Fact]
    public async Task The_first_request_creates_the_user_with_defaults_and_later_ones_add_nothing()
    {
        using var client = await fixture.CreateClientAsync(ApiFixture.Ada);

        var first = await GetMeAsync(client);
        var second = await GetMeAsync(client);

        Assert.Equal(new Me(ApiFixture.Ada.Id, ApiFixture.Ada.Name, "UTC", 4), first);
        Assert.Equal(first, second);
        Assert.Equal(1, await CountAsync("[identity].[Users]", "Id", ApiFixture.Ada));
        Assert.Equal(1, await CountAsync("[identity].[OutboxMessages]", "UserId", ApiFixture.Ada));
    }

    [Fact]
    public async Task Concurrent_first_requests_create_one_user_and_one_event()
    {
        using var client = await fixture.CreateClientAsync(ApiFixture.Grace);

        var responses = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(_ => client.GetAsync("/api/me", TestContext.Current.CancellationToken)));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Equal(1, await CountAsync("[identity].[Users]", "Id", ApiFixture.Grace));
        Assert.Equal(1, await CountAsync("[identity].[OutboxMessages]", "UserId", ApiFixture.Grace));
    }

    [Fact]
    public async Task A_new_user_gets_a_default_deck_and_preset()
    {
        using var client = await fixture.CreateClientAsync(ApiFixture.Katherine);

        await GetMeAsync(client);

        await TestModuleServices.EventuallyAsync(async () =>
            await CountAsync("[learning].[Decks]", "UserId", ApiFixture.Katherine) == 1
            && await CountAsync("[learning].[Presets]", "UserId", ApiFixture.Katherine) == 1);
    }

    [Fact]
    public async Task The_time_zone_can_be_changed()
    {
        using var client = await fixture.CreateClientAsync(ApiFixture.Margaret);

        var response = await PatchTimeZoneAsync(client, "Europe/Warsaw");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Europe/Warsaw", (await response.Content.ReadFromJsonAsync<Me>(TestContext.Current.CancellationToken))!.TimeZone);
        Assert.Equal("Europe/Warsaw", (await GetMeAsync(client)).TimeZone);
    }

    [Theory]
    [InlineData("Mars/Olympus_Mons")]
    [InlineData("Central European Standard Time")]
    [InlineData("../../etc/passwd")]
    [InlineData("")]
    [InlineData(null)]
    public async Task An_unknown_time_zone_is_refused(string? timeZone)
    {
        using var client = await fixture.CreateClientAsync(ApiFixture.Dorothy);

        var response = await PatchTimeZoneAsync(client, timeZone);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("UTC", (await GetMeAsync(client)).TimeZone);
    }

    private static Task<HttpResponseMessage> PatchTimeZoneAsync(HttpClient client, string? timeZone) =>
        client.PatchAsJsonAsync("/api/me", new { timeZone }, TestContext.Current.CancellationToken);

    private static async Task<Me> GetMeAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<Me>("/api/me", TestContext.Current.CancellationToken))!;

    private async Task<int> CountAsync(string table, string userColumn, TestUser user)
    {
        await using var connection = new SqlConnection(fixture.DatabaseConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand($"SELECT COUNT(*) FROM {table} WHERE {userColumn} = @id", connection);
        command.Parameters.AddWithValue("@id", user.Id);

        return Convert.ToInt32(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken));
    }

    private sealed record Me(Guid Id, string? DisplayName, string TimeZone, int DayStartHour);
}
