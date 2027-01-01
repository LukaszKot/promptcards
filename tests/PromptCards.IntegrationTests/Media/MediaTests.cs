using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web;

using PromptCards.IntegrationTests.Cards;

namespace PromptCards.IntegrationTests.Media;

[Collection(ApiCollection.Name)]
public class MediaTests(ApiFixture fixture)
{
    private const int Quota = 1024 * 1024 * 1024;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_uploaded_image_is_served_through_a_signed_URL()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Radia);
        var png = MediaApi.UniquePng();

        var media = await api.UploadAsync(png);

        Assert.Equal($"![](media:{media.Id})", media.Markdown);
        var (bytes, contentType) = await DownloadAsync(await GetSignedUrlAsync(api, media.Id));
        Assert.Equal(png, bytes);
        Assert.Equal("image/png", contentType);
    }

    [Fact]
    public async Task The_signed_URL_only_reads_and_expires_within_15_minutes()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Radia);
        var media = await api.UploadAsync(MediaApi.UniquePng());

        var url = await GetSignedUrlAsync(api, media.Id);

        var query = HttpUtility.ParseQueryString(url.Query);
        Assert.Equal("r", query["sp"]);
        Assert.InRange(DateTimeOffset.Parse(query["se"]!) - DateTimeOffset.UtcNow, TimeSpan.FromMinutes(13), TimeSpan.FromMinutes(16));
        Assert.DoesNotContain(ApiFixture.Radia.Id.ToString(), url.ToString());
    }

    [Fact]
    public async Task The_blob_cannot_be_read_without_a_signature()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Radia);
        var media = await api.UploadAsync(MediaApi.UniquePng());
        var url = new UriBuilder(await GetSignedUrlAsync(api, media.Id)) { Query = "" }.Uri;

        using var http = new HttpClient();

        Assert.False((await http.GetAsync(url, Cancellation)).IsSuccessStatusCode);
    }

    [Fact]
    public async Task An_SVG_is_stored_sanitised()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Radia);

        var media = await api.UploadAsync(MediaApi.Svg($"<script>alert(1)</script><text>{Guid.NewGuid()}</text>"));

        var (bytes, contentType) = await DownloadAsync(await GetSignedUrlAsync(api, media.Id));
        Assert.Equal("image/svg+xml", contentType);
        Assert.Contains("<text>", Encoding.UTF8.GetString(bytes));
        Assert.DoesNotContain("script", Encoding.UTF8.GetString(bytes));
    }

    [Fact]
    public async Task The_same_image_is_stored_once_per_user()
    {
        using var radia = await CardsApi.ForAsync(fixture, ApiFixture.Radia);
        using var barbara = await CardsApi.ForAsync(fixture, ApiFixture.Barbara);
        var png = MediaApi.UniquePng();

        var first = await radia.UploadAsync(png);
        var second = await radia.UploadAsync(png);
        var another = await barbara.UploadAsync(png);

        Assert.Equal(first, second);
        Assert.NotEqual(first.Id, another.Id);
        Assert.Equal(1, await CountByHashAsync(radia, png));
        Assert.Equal(1, await CountByHashAsync(barbara, png));
    }

    [Fact]
    public async Task Uploads_over_the_quota_are_refused_but_a_known_image_is_not()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Frances);
        var png = MediaApi.UniquePng();
        var media = await api.UploadAsync(png);
        await api.ExecuteAsync("UPDATE media.Media SET Size = @size WHERE UserId = @user AND Id = @id", ("@size", (long)Quota - png.Length), ("@id", media.Id));
        await api.UploadAsync(MediaApi.UniquePng());

        await api.AssertRefusedAsync(await api.PostMediaAsync(MediaApi.UniquePng()), HttpStatusCode.BadRequest, "media.quota-exceeded");

        Assert.Equal(media, await api.UploadAsync(png));
    }

    [Theory]
    [InlineData(0, "media.size-out-of-range")]
    [InlineData((5 * 1024 * 1024) + 1, "media.size-out-of-range")]
    [InlineData(100, "media.unsupported-type")]
    public async Task A_file_that_is_not_an_acceptable_image_is_refused(int size, string code)
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Radia);

        await api.AssertRefusedAsync(await api.PostMediaAsync(new byte[size]), HttpStatusCode.BadRequest, code);
    }

    [Fact]
    public async Task A_broken_SVG_is_refused()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Radia);

        await api.AssertRefusedAsync(await api.PostMediaAsync(MediaApi.Svg("<g>")), HttpStatusCode.BadRequest, "media.invalid-svg");
    }

    [Fact]
    public async Task Media_that_is_missing_or_another_user_s_is_not_found()
    {
        using var radia = await CardsApi.ForAsync(fixture, ApiFixture.Radia);
        using var barbara = await CardsApi.ForAsync(fixture, ApiFixture.Barbara);
        var media = await barbara.UploadAsync(MediaApi.UniquePng());

        await radia.AssertRefusedAsync(await radia.Client.GetAsync($"/api/media/{media.Id}", Cancellation), HttpStatusCode.NotFound, "media.not-found");
        await radia.AssertRefusedAsync(await radia.Client.GetAsync($"/api/media/{Guid.NewGuid()}", Cancellation), HttpStatusCode.NotFound, "media.not-found");
    }

    private static Task<int> CountByHashAsync(CardsApi api, byte[] bytes) =>
        api.ScalarAsync<int>("SELECT COUNT(*) FROM media.Media WHERE UserId = @user AND Sha256 = @hash", ("@hash", SHA256.HashData(bytes)));

    private async Task<Uri> GetSignedUrlAsync(CardsApi api, Guid id)
    {
        var response = await api.Client.GetAsync($"/api/media/{id}", Cancellation);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        return new UriBuilder(response.Headers.Location!) { Host = fixture.BlobEndpoint.Host, Port = fixture.BlobEndpoint.Port }.Uri;
    }

    private static async Task<(byte[] Bytes, string? ContentType)> DownloadAsync(Uri url)
    {
        using var http = new HttpClient();
        var response = await http.GetAsync(url, Cancellation);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadAsByteArrayAsync(Cancellation), response.Content.Headers.ContentType?.MediaType);
    }
}
