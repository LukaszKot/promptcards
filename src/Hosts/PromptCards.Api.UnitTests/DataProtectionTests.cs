using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace PromptCards.Api.UnitTests;

public class DataProtectionTests
{
    [Fact]
    public void Application_name_is_PromptCards()
    {
        using var services = Services([]);

        var options = services.GetRequiredService<IOptions<DataProtectionOptions>>().Value;

        Assert.Equal("PromptCards", options.ApplicationDiscriminator);
    }

    [Fact]
    public void Keys_persist_to_blob_storage_wrapped_by_the_key_vault_key()
    {
        using var services = Services(FullSettings());

        var options = services.GetRequiredService<IOptions<KeyManagementOptions>>().Value;

        Assert.Equal("AzureBlobXmlRepository", options.XmlRepository?.GetType().Name);
        Assert.Equal("AzureKeyVaultXmlEncryptor", options.XmlEncryptor?.GetType().Name);
    }

    [Theory]
    [InlineData("DataProtection:KeyIdentifier")]
    [InlineData("DataProtection:ClientId")]
    public void Persisting_keys_without_a_required_setting_fails(string missingSetting)
    {
        var settings = FullSettings();
        settings.Remove(missingSetting);

        var exception = Assert.Throws<InvalidOperationException>(() => Services(settings));

        Assert.Contains(missingSetting, exception.Message);
    }

    [Fact]
    public void Without_a_blob_uri_keys_are_not_persisted()
    {
        using var services = Services([]);

        var options = services.GetRequiredService<IOptions<KeyManagementOptions>>().Value;

        Assert.Null(options.XmlRepository);
        Assert.Null(options.XmlEncryptor);
    }

    private static Dictionary<string, string?> FullSettings() => new()
    {
        ["DataProtection:BlobUri"] = "https://example.blob.core.windows.net/data-protection/keys.xml",
        ["DataProtection:KeyIdentifier"] = "https://example.vault.azure.net/keys/data-protection",
        ["DataProtection:ClientId"] = Guid.NewGuid().ToString(),
    };

    private static ServiceProvider Services(Dictionary<string, string?> settings) =>
        new ServiceCollection()
            .AddPromptCardsDataProtection(new ConfigurationBuilder().AddInMemoryCollection(settings).Build())
            .BuildServiceProvider();
}
