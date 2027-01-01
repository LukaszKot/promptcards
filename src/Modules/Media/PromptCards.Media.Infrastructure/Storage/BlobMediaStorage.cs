using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Blobs.Specialized;
using Azure.Storage.Sas;

using PromptCards.Media.Application;
using PromptCards.Media.Domain.ValueObjects;

namespace PromptCards.Media.Infrastructure.Storage;

internal sealed class BlobMediaStorage(BlobContainerClient container, TimeProvider timeProvider) : IMediaStorage
{
    public Task UploadAsync(BlobPath path, ImageContent image, CancellationToken cancellationToken) =>
        container.GetBlobClient(path.Value).UploadAsync(
            BinaryData.FromBytes(image.Bytes),
            new BlobUploadOptions { HttpHeaders = new BlobHttpHeaders { ContentType = image.Mime.Value } },
            cancellationToken);

    public Task DeleteAsync(BlobPath path, CancellationToken cancellationToken) =>
        container.GetBlobClient(path.Value).DeleteIfExistsAsync(cancellationToken: cancellationToken);

    public async Task<Uri> GetReadUrlAsync(BlobPath path, TimeSpan lifetime, CancellationToken cancellationToken)
    {
        var blob = container.GetBlobClient(path.Value);
        var expiresOn = timeProvider.GetUtcNow() + lifetime;
        if (blob.CanGenerateSasUri)
        {
            return blob.GenerateSasUri(BlobSasPermissions.Read, expiresOn);
        }

        var key = await container.GetParentBlobServiceClient().GetUserDelegationKeyAsync(null, expiresOn, cancellationToken);

        return blob.GenerateUserDelegationSasUri(BlobSasPermissions.Read, expiresOn, key.Value);
    }
}
