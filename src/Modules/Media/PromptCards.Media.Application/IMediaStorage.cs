using PromptCards.Media.Domain.ValueObjects;

namespace PromptCards.Media.Application;

public interface IMediaStorage
{
    Task UploadAsync(BlobPath path, ImageContent image, CancellationToken cancellationToken);

    Task DeleteAsync(BlobPath path, CancellationToken cancellationToken);

    Task<Uri> GetReadUrlAsync(BlobPath path, TimeSpan lifetime, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<BlobPath, Uri>> GetReadUrlsAsync(
        IReadOnlyCollection<BlobPath> paths, TimeSpan lifetime, CancellationToken cancellationToken);
}
