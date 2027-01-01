using System.Net;

using PromptCards.IntegrationTests.Cards;

namespace PromptCards.IntegrationTests.Media;

[Collection(ApiCollection.Name)]
public class MediaCleanupTests(ApiFixture fixture)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Media_unreferenced_for_30_days_is_deleted_with_its_blob()
    {
        using var radia = await CardsApi.ForAsync(fixture, ApiFixture.Radia);
        using var barbara = await CardsApi.ForAsync(fixture, ApiFixture.Barbara);
        var expired = await radia.UploadAsync(MediaApi.UniquePng());
        var another = await barbara.UploadAsync(MediaApi.UniquePng());
        var recent = await radia.UploadAsync(MediaApi.UniquePng());
        await SetUnreferencedAsync(radia, expired.Id, days: 31);
        await SetUnreferencedAsync(barbara, another.Id, days: 31);
        await SetUnreferencedAsync(radia, recent.Id, days: 29);

        await fixture.RunNightlyAsync();

        await AssertDeletedAsync(radia, expired.Id);
        await AssertDeletedAsync(barbara, another.Id);
        await AssertKeptAsync(radia, recent.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await radia.Client.GetAsync($"/api/media/{expired.Id}", Cancellation)).StatusCode);
    }

    [Theory]
    [InlineData("basic", false)]
    [InlineData("basic", true)]
    [InlineData("cloze", false)]
    public async Task Media_that_a_card_shows_is_kept(string type, bool inTrash)
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Radia);
        var media = await api.UploadAsync(MediaApi.UniquePng());
        var text = new string('x', 5000);
        var card = await api.CreateOneAsync(type, type == "cloze"
            ? new { text = CardsApi.Unique($"{{{{c1::{media.Markdown}}}}}"), extra = text }
            : new { front = CardsApi.Unique("Q"), back = $"{text} ![cat](media:{media.Id.ToString().ToUpperInvariant()})" });
        if (inTrash)
        {
            (await api.Client.DeleteAsync($"/api/cards/{card.CardId}", Cancellation)).EnsureSuccessStatusCode();
        }

        await SetUnreferencedAsync(api, media.Id, days: 31);

        await fixture.RunNightlyAsync();

        await AssertKeptAsync(api, media.Id);
        Assert.Equal(0, await CountUnreferencedAsync(api, media.Id));
    }

    [Fact]
    public async Task The_30_days_start_when_the_last_reference_goes()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Radia);
        var media = await api.UploadAsync(MediaApi.UniquePng());
        var front = CardsApi.Unique("Q");
        var card = await api.CreateOneAsync("basic", new { front, back = media.Markdown });
        await api.ExecuteAsync("UPDATE media.Media SET CreatedAt = DATEADD(day, -90, CreatedAt) WHERE UserId = @user AND Id = @id", ("@id", media.Id));
        await fixture.RunNightlyAsync();
        await api.UpdateAsync(card.CardId, new { fields = new { front, back = "no image" } });

        await fixture.RunNightlyAsync();

        await AssertKeptAsync(api, media.Id);
        Assert.Equal(1, await CountUnreferencedAsync(api, media.Id));
    }

    [Fact]
    public async Task Another_user_s_card_does_not_keep_media()
    {
        using var radia = await CardsApi.ForAsync(fixture, ApiFixture.Radia);
        using var barbara = await CardsApi.ForAsync(fixture, ApiFixture.Barbara);
        var media = await radia.UploadAsync(MediaApi.UniquePng());
        await barbara.CreateOneAsync("basic", new { front = CardsApi.Unique("Q"), back = media.Markdown });
        await SetUnreferencedAsync(radia, media.Id, days: 31);

        await fixture.RunNightlyAsync();

        await AssertDeletedAsync(radia, media.Id);
    }

    [Fact]
    public async Task Uploading_again_restarts_the_30_days()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Radia);
        var png = MediaApi.UniquePng();
        var media = await api.UploadAsync(png);
        await SetUnreferencedAsync(api, media.Id, days: 31);
        Assert.Equal(media, await api.UploadAsync(png));

        await fixture.RunNightlyAsync();

        await AssertKeptAsync(api, media.Id);
    }

    private static Task SetUnreferencedAsync(CardsApi api, Guid id, int days) =>
        api.ExecuteAsync(
            "UPDATE media.Media SET UnreferencedSince = DATEADD(day, -@days, SYSUTCDATETIME()) WHERE UserId = @user AND Id = @id",
            ("@days", days),
            ("@id", id));

    private static Task<int> CountUnreferencedAsync(CardsApi api, Guid id) =>
        api.ScalarAsync<int>("SELECT COUNT(*) FROM media.Media WHERE UserId = @user AND Id = @id AND UnreferencedSince IS NOT NULL", ("@id", id));

    private async Task AssertKeptAsync(CardsApi api, Guid id)
    {
        Assert.Equal(1, await api.CountMediaAsync(id));
        Assert.True(await BlobExistsAsync(id));
    }

    private async Task AssertDeletedAsync(CardsApi api, Guid id)
    {
        Assert.Equal(0, await api.CountMediaAsync(id));
        Assert.False(await BlobExistsAsync(id));
    }

    private async Task<bool> BlobExistsAsync(Guid id) =>
        (await fixture.MediaContainer.GetBlobClient(id.ToString()).ExistsAsync(Cancellation)).Value;
}
