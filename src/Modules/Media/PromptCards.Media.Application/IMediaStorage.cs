using PromptCards.Media.Domain.ValueObjects;

namespace PromptCards.Media.Application;

public interface IMediaStorage
{
    Task UploadAsync(BlobPath path, ImageContent image, CancellationToken cancellationToken);

    Task DeleteAsync(BlobPath path, CancellationToken cancellationToken);

    Task<Uri> GetReadUrlAsync(BlobPath path, TimeSpan lifetime, CancellationToken cancellationToken);
}
