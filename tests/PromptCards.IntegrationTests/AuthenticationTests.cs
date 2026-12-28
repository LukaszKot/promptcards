using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

namespace PromptCards.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AuthenticationTests(ApiFixture fixture)
{
    [Fact]
    public async Task Me_without_a_token_returns_401()
    {
        using var response = await GetMeAsync(null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(TokenKey.WrongAudience, "audience")]
    [InlineData(TokenKey.WrongIssuer, "issuer")]
    [InlineData(TokenKey.Expired, "expired")]
    public async Task Me_with_an_invalid_token_returns_401_and_the_reason(string tokenKey, string reason)
    {
        using var response = await GetMeAsync(await fixture.TokenAsync(tokenKey));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains(reason, response.Headers.WwwAuthenticate.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Me_with_a_token_signed_by_another_key_returns_401()
    {
        var token = await fixture.TokenAsync(ApiFixture.Ada.TokenKey);
        var content = token[..token.LastIndexOf('.')];
        using var anotherKey = RSA.Create(2048);
        var signature = anotherKey.SignData(Encoding.ASCII.GetBytes(content), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        using var response = await GetMeAsync($"{content}.{Convert.ToBase64String(signature).TrimEnd('=').Replace('+', '-').Replace('/', '_')}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("signature", response.Headers.WwwAuthenticate.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(TokenKey.NoObjectId)]
    [InlineData(TokenKey.EmptyObjectId)]
    public async Task Me_without_a_user_in_the_token_returns_401(string tokenKey)
    {
        using var response = await GetMeAsync(await fixture.TokenAsync(tokenKey));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(TokenKey.NoScope)]
    [InlineData(TokenKey.AnotherScope)]
    public async Task Me_without_the_scope_returns_403(string tokenKey)
    {
        using var response = await GetMeAsync(await fixture.TokenAsync(tokenKey));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Health_needs_no_token()
    {
        using var client = fixture.CreateClient();

        using var response = await client.GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData(ApiFixture.AllowedOrigin, true)]
    [InlineData("https://another.example.test", false)]
    public async Task Only_the_configured_origin_may_call_from_a_browser(string origin, bool allowed)
    {
        using var client = fixture.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/me");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "PATCH");

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(allowed, response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    private async Task<HttpResponseMessage> GetMeAsync(string? token)
    {
        using var client = fixture.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/me");
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
