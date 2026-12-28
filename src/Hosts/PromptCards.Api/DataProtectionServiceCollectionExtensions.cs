using Azure.Identity;

using Microsoft.AspNetCore.DataProtection;

namespace PromptCards.Api;

public static class DataProtectionServiceCollectionExtensions
{
    public static IServiceCollection AddPromptCardsDataProtection(
        this IServiceCollection services, IConfiguration configuration)
    {
        var builder = services.AddDataProtection().SetApplicationName("PromptCards");

        var blobUri = configuration["DataProtection:BlobUri"];
        if (string.IsNullOrEmpty(blobUri))
        {
            return services;
        }

        var keyIdentifier = Required(configuration, "DataProtection:KeyIdentifier");
        var clientId = Required(configuration, "DataProtection:ClientId");
        var credential = new ManagedIdentityCredential(ManagedIdentityId.FromUserAssignedClientId(clientId));

        builder
            .PersistKeysToAzureBlobStorage(new Uri(blobUri), credential)
            .ProtectKeysWithAzureKeyVault(new Uri(keyIdentifier), credential);

        return services;
    }

    private static string Required(IConfiguration configuration, string key) =>
        configuration[key] is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"{key} is required with DataProtection:BlobUri.");
}
