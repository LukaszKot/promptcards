using System.Text.Json;
using System.Text.Json.Nodes;

using DotNet.Testcontainers.Builders;

namespace PromptCards.IntegrationTests;

[Collection(ApiCollection.Name)]
public class OpenApiDocumentTests(ApiFixture fixture)
{
    [Fact]
    public async Task The_clients_document_matches_the_one_the_api_serves()
    {
        using var client = fixture.CreateClient();
        var committedPath = Path.Combine(CommonDirectoryPath.GetGitDirectory().DirectoryPath, "openapi", "v1.json");

        var served = await client.GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken);
        var committed = await File.ReadAllTextAsync(committedPath, TestContext.Current.CancellationToken);

        Assert.Equal(WithoutServers(committed), WithoutServers(served));
    }

    private static string WithoutServers(string json)
    {
        var document = JsonNode.Parse(json)!.AsObject();
        document.Remove("servers");

        return document.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }
}
