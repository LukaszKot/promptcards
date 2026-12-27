using System.Net;
using System.Net.Http.Headers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace PromptCards.Api.Tests;

public class AuthenticationTests(AuthenticatedApiFactory factory) : IClassFixture<AuthenticatedApiFactory>
{
    public static TheoryData<string, string> RejectedTokens => new()
    {
        { "wrong audience", AuthenticatedApiFactory.Token(audience: "another-app") },
        { "wrong issuer", AuthenticatedApiFactory.Token(issuer: "https://another.example.test") },
        { "wrong signing key", AuthenticatedApiFactory.Token(signingKey: new SymmetricSecurityKey([.. Enumerable.Repeat((byte)1, 32)])) },
        { "expired", AuthenticatedApiFactory.Token(expired: true) },
        { "no oid", AuthenticatedApiFactory.Token(oid: null) },
        { "empty oid", AuthenticatedApiFactory.Token(oid: Guid.Empty.ToString()) },
    };

    [Fact]
    public async Task Me_without_a_token_returns_401() =>
        Assert.Equal(HttpStatusCode.Unauthorized, await GetMeAsync(null));

    [Theory]
    [MemberData(nameof(RejectedTokens))]
    public async Task Me_with_a_rejected_token_returns_401(string reason, string token)
    {
        Assert.NotEmpty(reason);
        Assert.Equal(HttpStatusCode.Unauthorized, await GetMeAsync(token));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("another_scope")]
    public async Task Me_without_the_scope_returns_403(string? scope) =>
        Assert.Equal(HttpStatusCode.Forbidden, await GetMeAsync(AuthenticatedApiFactory.Token(scope: scope)));

    [Fact]
    public async Task Health_needs_no_token()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public void Every_endpoint_except_health_requires_authorization()
    {
        var endpoints = factory.Services.GetServices<EndpointDataSource>()
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText != "/health")
            .ToList();

        Assert.NotEmpty(endpoints);
        Assert.All(endpoints, endpoint => Assert.Contains(
            endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>(),
            authorize => authorize.Policy == "ApiUser"));
    }

    [Theory]
    [InlineData(AuthenticatedApiFactory.AllowedOrigin, true)]
    [InlineData("https://another.example.test", false)]
    public async Task Only_the_configured_origin_may_call_from_a_browser(string origin, bool allowed)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/me");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "PATCH");

        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(allowed, response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    private async Task<HttpStatusCode> GetMeAsync(string? token)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/me");
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        return response.StatusCode;
    }
}
