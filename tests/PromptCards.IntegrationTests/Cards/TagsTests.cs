using System.Net.Http.Json;

namespace PromptCards.IntegrationTests.Cards;

[Collection(ApiCollection.Name)]
public class TagsTests(ApiFixture fixture)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Each_tag_in_use_is_listed_once_by_name()
    {
        using var annie = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        using var mary = await CardsApi.ForAsync(fixture, ApiFixture.Mary);
        var prefix = $"t{Guid.NewGuid():N}";
        await CreateAsync(annie, $"{prefix}::b", $"{prefix}::a");
        await CreateAsync(annie, $"{prefix}::B");
        await CreateAsync(mary, $"{prefix}::mary");
        var trashed = await CreateAsync(annie, $"{prefix}::trashed");
        (await annie.Client.DeleteAsync($"/api/cards/{trashed.CardId}", Cancellation)).EnsureSuccessStatusCode();

        var tags = (await annie.Client.GetFromJsonAsync<TagList>("/api/tags", Cancellation))!.Tags;

        Assert.Equal(
            [$"{prefix}::a", $"{prefix}::b"],
            tags.Where(tag => tag.StartsWith(prefix, StringComparison.Ordinal)).Select(tag => tag.ToLowerInvariant()));
    }

    private static Task<CardsApi.Created> CreateAsync(CardsApi api, params string[] tags) =>
        api.CreateOneAsync("basic", new { front = CardsApi.Unique("Q"), back = "A" }, tags);

    private sealed record TagList(IReadOnlyList<string> Tags);
}
