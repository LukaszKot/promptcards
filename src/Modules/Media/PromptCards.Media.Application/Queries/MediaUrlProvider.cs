using Microsoft.EntityFrameworkCore;

using PromptCards.Media.Contracts;
using PromptCards.Media.Domain.ValueObjects;

namespace PromptCards.Media.Application.Queries;

public sealed class MediaUrlProvider(IMediaDbContext db, IMediaStorage storage) : IMediaUrlProvider
{
    public async Task<IReadOnlyDictionary<Guid, Uri>> GetUrlsAsync(
        IReadOnlyCollection<Guid> ids, TimeSpan lifetime, CancellationToken cancellationToken)
    {
        var paths = new Dictionary<Guid, BlobPath>();
        foreach (var mediaIds in ids.Select(MediaFileId.Create).Where(id => id.IsSuccess).Select(id => id.Value).Chunk(1000))
        {
            await db.MediaFiles.Where(media => mediaIds.Contains(media.Id))
                .Select(media => new { media.Id, media.BlobPath })
                .ForEachAsync(media => paths.Add(media.Id.Value, media.BlobPath), cancellationToken);
        }

        var urls = await storage.GetReadUrlsAsync(paths.Values, lifetime, cancellationToken);

        return paths.ToDictionary(path => path.Key, path => urls[path.Value]);
    }
}
