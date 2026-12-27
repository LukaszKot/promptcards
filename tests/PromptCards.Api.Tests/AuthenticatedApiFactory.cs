using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace PromptCards.Api.Tests;

public sealed class AuthenticatedApiFactory : WebApplicationFactory<Program>
{
    public const string AllowedOrigin = "https://web.example.test";

    private const string Issuer = "https://issuer.example.test";
    private const string Audience = "promptcards-api-test";

    private static readonly SymmetricSecurityKey SigningKey = new(new byte[32]);

    public static string Token(
        string issuer = Issuer,
        string audience = Audience,
        string? scope = "access_as_user",
        string? oid = "00000000-0000-0000-0000-0000000000a1",
        bool expired = false,
        SecurityKey? signingKey = null)
    {
        var claims = new Dictionary<string, object>();
        if (scope is not null)
        {
            claims["scp"] = scope;
        }

        if (oid is not null)
        {
            claims["oid"] = oid;
        }

        var issuedAt = DateTime.UtcNow.AddHours(expired ? -2 : 0);

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            IssuedAt = issuedAt,
            NotBefore = issuedAt,
            Expires = issuedAt.AddHours(1),
            Claims = claims,
            SigningCredentials = new SigningCredentials(signingKey ?? SigningKey, SecurityAlgorithms.HmacSha256),
        });
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Cors:AllowedOrigins:0", AllowedOrigin);
        builder.ConfigureTestServices(services => services.Configure<JwtBearerOptions>(
            JwtBearerDefaults.AuthenticationScheme,
            options =>
            {
                options.Audience = Audience;
                options.Configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
                options.Configuration.SigningKeys.Add(SigningKey);
            }));
    }
}
