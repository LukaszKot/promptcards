using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Azure.Storage.Blobs;

using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Images;

using Microsoft.Data.SqlClient;

using Testcontainers.Azurite;
using Testcontainers.MsSql;
using Testcontainers.ServiceBus;

namespace PromptCards.IntegrationTests;

public sealed class ApiFixture : IAsyncLifetime
{
    public const string QueueName = "api";
    public const string AllowedOrigin = "https://web.example.test";

    public static readonly TestUser Ada = new(Guid.NewGuid(), "Ada Lovelace");
    public static readonly TestUser Grace = new(Guid.NewGuid(), "Grace Hopper");
    public static readonly TestUser Katherine = new(Guid.NewGuid(), "Katherine Johnson");
    public static readonly TestUser Margaret = new(Guid.NewGuid(), "Margaret Hamilton");
    public static readonly TestUser Dorothy = new(Guid.NewGuid(), "Dorothy Vaughan");
    public static readonly TestUser Annie = new(Guid.NewGuid(), "Annie Easley");
    public static readonly TestUser Mary = new(Guid.NewGuid(), "Mary Jackson");

    public static readonly TestUser Radia = new(Guid.NewGuid(), "Radia Perlman");
    public static readonly TestUser Barbara = new(Guid.NewGuid(), "Barbara Liskov");
    public static readonly TestUser Frances = new(Guid.NewGuid(), "Frances Allen");
    public static readonly TestUser Hedy = new(Guid.NewGuid(), "Hedy Lamarr");
    public static readonly TestUser Jean = new(Guid.NewGuid(), "Jean Bartik");
    public static readonly TestUser Evelyn = new(Guid.NewGuid(), "Evelyn Boyd Granville");
    public static readonly TestUser Joan = new(Guid.NewGuid(), "Joan Clarke");
    public static readonly TestUser Shafi = new(Guid.NewGuid(), "Shafi Goldwasser");

    private static readonly TestUser[] Users = [Ada, Grace, Katherine, Margaret, Dorothy, Annie, Mary, Radia, Barbara, Frances, Hedy, Jean, Evelyn, Joan, Shafi];

    private const string Database = "promptcards";
    private const string Audience = "promptcards-api-test";
    private const string ServiceBusAlias = "servicebus";
    private const string IssuerAlias = "issuer";
    private const string AzuriteAlias = "azurite";
    private const int IssuerPort = 8080;
    private const int ApiPort = 8080;

    private const string MediaConnectionString =
        $"DefaultEndpointsProtocol=http;AccountName={AzuriteBuilder.AccountName};AccountKey={AzuriteBuilder.AccountKey};"
        + $"BlobEndpoint=http://{AzuriteAlias}:10000/{AzuriteBuilder.AccountName}";

    private readonly SqlServerFixture _sqlServer = new();
    private readonly ServiceBusContainer _serviceBus;
    private readonly IContainer _issuer;
    private readonly AzuriteContainer _azurite;
    private readonly IFutureDockerImage _apiImage;
    private IContainer? _api;

    public ApiFixture()
    {
        _serviceBus = new ServiceBusBuilder("mcr.microsoft.com/azure-messaging/servicebus-emulator:2.0.1")
            .WithAcceptLicenseAgreement(true)
            .WithConfig(Path.Combine(AppContext.BaseDirectory, "servicebus-config.json"))
            .WithMsSqlContainer(_sqlServer.Network, _sqlServer.Container, SqlServerFixture.SqlServerAlias, MsSqlBuilder.DefaultPassword)
            .WithNetworkAliases(ServiceBusAlias)
            .Build();
        _issuer = new ContainerBuilder("ghcr.io/navikt/mock-oauth2-server:8.0.1")
            .WithNetwork(_sqlServer.Network)
            .WithNetworkAliases(IssuerAlias)
            .WithPortBinding(IssuerPort, true)
            .WithEnvironment("JSON_CONFIG", IssuerConfig())
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r =>
                r.ForPort(IssuerPort).ForPath("/default/.well-known/openid-configuration")))
            .Build();
        _azurite = new AzuriteBuilder("mcr.microsoft.com/azure-storage/azurite:3.35.0")
            .WithCommand("--skipApiVersionCheck")
            .WithNetwork(_sqlServer.Network)
            .WithNetworkAliases(AzuriteAlias)
            .Build();
        _apiImage = new ImageFromDockerfileBuilder()
            .WithDockerfileDirectory(CommonDirectoryPath.GetGitDirectory(), string.Empty)
            .WithDockerfile("src/Hosts/PromptCards.Api/Dockerfile")
            .Build();
    }

    public string ServiceBusConnectionString => _serviceBus.GetConnectionString();

    public string DatabaseConnectionString =>
        new SqlConnectionStringBuilder(_sqlServer.ConnectionString) { InitialCatalog = Database }.ConnectionString;

    public Uri BlobEndpoint => new(_azurite.GetBlobEndpoint());

    public BlobContainerClient MediaContainer => new(_azurite.GetConnectionString(), "media");

    public HttpClient CreateClient() =>
        new(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = new Uri($"http://{_api!.Hostname}:{_api.GetMappedPublicPort(ApiPort)}") };

    public async Task<HttpClient> CreateClientAsync(TestUser user)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await TokenAsync(user.TokenKey));

        return client;
    }

    public async Task<string> TokenAsync(string tokenKey)
    {
        using var http = new HttpClient();
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"http://{_issuer.Hostname}:{_issuer.GetMappedPublicPort(IssuerPort)}/default/token")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = "promptcards-integration-tests",
                ["client_secret"] = "test-secret",
                ["scope"] = tokenKey,
            }),
        };
        request.Headers.Host = $"{IssuerAlias}:{IssuerPort}";

        using var response = await http.SendAsync(request, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<TokenResponse>(TestContext.Current.CancellationToken);

        return token!.AccessToken;
    }

    public async Task<string> ApiLogsAsync()
    {
        var (stdout, _) = await _api!.GetLogsAsync(ct: TestContext.Current.CancellationToken);

        return stdout;
    }

    public async Task RunNightlyAsync()
    {
        await using var nightly = new ContainerBuilder(_sqlServer.JobsImage)
            .WithNetwork(_sqlServer.Network)
            .WithCommand("nightly")
            .WithEnvironment("ConnectionStrings__PromptCards", _sqlServer.NetworkConnectionString(Database))
            .WithEnvironment("Media__ConnectionString", MediaConnectionString)
            .Build();
        await nightly.StartAsync(TestContext.Current.CancellationToken);
        var exitCode = await nightly.GetExitCodeAsync(TestContext.Current.CancellationToken);
        var (stdout, stderr) = await nightly.GetLogsAsync(ct: TestContext.Current.CancellationToken);

        Assert.True(exitCode == 0, $"{stdout}\n{stderr}");
    }

    public async ValueTask InitializeAsync()
    {
        var createApiImage = _apiImage.CreateAsync();
        await _sqlServer.InitializeAsync();
        await Task.WhenAll(_serviceBus.StartAsync(), _issuer.StartAsync(), _azurite.StartAsync(), createApiImage, MigrateAsync());
        await MediaContainer.CreateAsync();

        _api = new ContainerBuilder(_apiImage)
            .WithNetwork(_sqlServer.Network)
            .WithPortBinding(ApiPort, true)
            .WithEnvironment("Authentication__Authority", $"http://{IssuerAlias}:{IssuerPort}/default")
            .WithEnvironment("Authentication__Audience", Audience)
            .WithEnvironment("Authentication__RequireHttpsMetadata", "false")
            .WithEnvironment("Cors__AllowedOrigins__0", AllowedOrigin)
            .WithEnvironment("ConnectionStrings__PromptCards", _sqlServer.NetworkConnectionString(Database))
            .WithEnvironment(
                "ServiceBus__ConnectionString",
                $"Endpoint=sb://{ServiceBusAlias};SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;")
            .WithEnvironment("ServiceBus__QueueName", QueueName)
            .WithEnvironment("Media__ConnectionString", MediaConnectionString)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r =>
                r.ForPort(ApiPort).ForPath("/health")))
            .Build();
        await _api.StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_api is not null)
        {
            await _api.DisposeAsync();
        }

        await _azurite.DisposeAsync();
        await _issuer.DisposeAsync();
        await _serviceBus.DisposeAsync();
        await _apiImage.DisposeAsync();
        await _sqlServer.DisposeAsync();
    }

    private async Task MigrateAsync()
    {
        await using var migrate = new ContainerBuilder(_sqlServer.JobsImage)
            .WithNetwork(_sqlServer.Network)
            .WithCommand("migrate")
            .WithEnvironment("ConnectionStrings__PromptCards", _sqlServer.NetworkConnectionString(Database))
            .Build();
        await migrate.StartAsync();
        if (await migrate.GetExitCodeAsync() != 0)
        {
            var (stdout, stderr) = await migrate.GetLogsAsync();
            throw new InvalidOperationException($"The migrations failed.\n{stdout}\n{stderr}");
        }
    }

    private static string IssuerConfig() => JsonSerializer.Serialize(new
    {
        interactiveLogin = false,
        tokenCallbacks = new[]
        {
            new
            {
                issuerId = "default",
                tokenExpiry = 3600,
                requestMappings = Users.Select(user => Mapping(user.TokenKey, Claims(user)))
                    .Append(Mapping(TokenKey.WrongAudience, Claims(Ada, ("aud", new[] { "another-app" }))))
                    .Append(Mapping(TokenKey.WrongIssuer, Claims(Ada, ("iss", "https://another.example.test"))))
                    .Append(Mapping(TokenKey.Expired, Claims(Ada, ("nbf", 1_600_000_000), ("exp", 1_600_003_600))))
                    .Append(Mapping(TokenKey.NoObjectId, Claims(Ada, ("oid", null))))
                    .Append(Mapping(TokenKey.EmptyObjectId, Claims(Ada, ("oid", Guid.Empty))))
                    .Append(Mapping(TokenKey.NoScope, Claims(Ada, ("scp", null))))
                    .Append(Mapping(TokenKey.AnotherScope, Claims(Ada, ("scp", "another_scope")))),
            },
        },
    });

    private static object Mapping(string tokenKey, Dictionary<string, object> claims) =>
        new { requestParam = "scope", match = tokenKey, claims };

    private static Dictionary<string, object> Claims(TestUser user, params (string Name, object? Value)[] changes)
    {
        var claims = new Dictionary<string, object>
        {
            ["sub"] = user.Id,
            ["oid"] = user.Id,
            ["name"] = user.Name,
            ["aud"] = new[] { Audience },
            ["scp"] = "access_as_user",
        };
        foreach (var (name, value) in changes)
        {
            claims.Remove(name);
            if (value is not null)
            {
                claims[name] = value;
            }
        }

        return claims;
    }

    private sealed record TokenResponse([property: JsonPropertyName("access_token")] string AccessToken);
}
