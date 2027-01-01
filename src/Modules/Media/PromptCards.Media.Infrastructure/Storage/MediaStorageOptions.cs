using Azure.Identity;
using Azure.Storage.Blobs;

namespace PromptCards.Media.Infrastructure.Storage;

public sealed class MediaStorageOptions
{
    public const string Section = "Media";

    private const string ContainerName = "media";

    public Uri? ContainerUri { get; set; }

    public string? ClientId { get; set; }

    public string? ConnectionString { get; set; }

    internal BlobContainerClient CreateClient()
    {
        if (!string.IsNullOrEmpty(ConnectionString))
        {
            return new BlobContainerClient(ConnectionString, ContainerName);
        }

        if (ContainerUri is null || string.IsNullOrEmpty(ClientId))
        {
            throw new InvalidOperationException("Media:ContainerUri and Media:ClientId are required without Media:ConnectionString.");
        }

        return new BlobContainerClient(
            ContainerUri,
            new ManagedIdentityCredential(ManagedIdentityId.FromUserAssignedClientId(ClientId)));
    }
}
