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

    public async Task<Uri> GetReadUrlAsync(BlobPath path, TimeSpan lifetime, CancellationToken cancellationToken) =>
        (await GetReadUrlsAsync([path], lifetime, cancellationToken))[path];

    public async Task<IReadOnlyDictionary<BlobPath, Uri>> GetReadUrlsAsync(
        IReadOnlyCollection<BlobPath> paths, TimeSpan lifetime, CancellationToken cancellationToken)
    {
        if (paths.Count == 0)
        {
            return new Dictionary<BlobPath, Uri>();
        }

        var expiresOn = timeProvider.GetUtcNow() + lifetime;
        if (container.CanGenerateSasUri)
        {
            return paths.ToDictionary(path => path, path => container.GetBlobClient(path.Value).GenerateSasUri(BlobSasPermissions.Read, expiresOn));
        }

        var key = await container.GetParentBlobServiceClient().GetUserDelegationKeyAsync(null, expiresOn, cancellationToken);

        return paths.ToDictionary(
            path => path,
            path => container.GetBlobClient(path.Value).GenerateUserDelegationSasUri(BlobSasPermissions.Read, expiresOn, key.Value));
    }
}
