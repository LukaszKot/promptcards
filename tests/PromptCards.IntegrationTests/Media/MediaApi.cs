using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;

using PromptCards.IntegrationTests.Cards;

namespace PromptCards.IntegrationTests.Media;

internal static class MediaApi
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static byte[] UniquePng() => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. Guid.NewGuid().ToByteArray()];

    public static byte[] Svg(string content) => Encoding.UTF8.GetBytes($"<svg xmlns=\"http://www.w3.org/2000/svg\">{content}</svg>");

    public static async Task<HttpResponseMessage> PostMediaAsync(this CardsApi api, byte[] bytes)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        using var form = new MultipartFormDataContent { { file, "file", "notes.txt" } };

        return await api.Client.PostAsync("/api/media", form, Cancellation);
    }

    public static async Task<Uploaded> UploadAsync(this CardsApi api, byte[] bytes)
    {
        var response = await api.PostMediaAsync(bytes);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<Uploaded>(Cancellation))!;
    }

    public static Task<int> CountMediaAsync(this CardsApi api, Guid id) =>
        api.ScalarAsync<int>("SELECT COUNT(*) FROM media.Media WHERE UserId = @user AND Id = @id", ("@id", id));

    public sealed record Uploaded(Guid Id, string Markdown);
}
