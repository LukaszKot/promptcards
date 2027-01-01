using Mediator;

using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Contracts;
using PromptCards.Media.Contracts;
using PromptCards.Media.Domain.Aggregates;

namespace PromptCards.Media.Application.Commands;

public sealed class CleanUpMediaHandler(IMediaDbContext db, IMediaStorage storage, IReferencedMediaProvider referencedMedia, TimeProvider timeProvider)
    : ICommandHandler<CleanUpMediaCommand>
{
    public async ValueTask<Unit> Handle(CleanUpMediaCommand command, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var referenced = await referencedMedia.GetIdsAsync(cancellationToken);
        var media = await db.MediaFiles.AsNoTracking().ToListAsync(cancellationToken);
        var (used, unused) = (media.Where(IsUsed).ToList(), media.Where(file => !IsUsed(file)).ToList());

        await SetUnreferencedAsync(used.Where(file => file.UnreferencedSince is not null), null, cancellationToken);
        await SetUnreferencedAsync(unused.Where(file => file.UnreferencedSince is null), now, cancellationToken);
        foreach (var expired in unused.Where(file => file.IsExpired(now)))
        {
            await DeleteAsync(expired, cancellationToken);
        }

        return Unit.Value;

        bool IsUsed(MediaFile file) => referenced.Contains(file.Id.Value);
    }

    private async Task SetUnreferencedAsync(IEnumerable<MediaFile> media, DateTimeOffset? since, CancellationToken cancellationToken)
    {
        foreach (var ids in media.Select(file => file.Id).Chunk(1000))
        {
            await db.MediaFiles.Where(file => ids.Contains(file.Id))
                .ExecuteUpdateAsync(setters => setters.SetProperty(file => file.UnreferencedSince, since), cancellationToken);
        }
    }

    private async Task DeleteAsync(MediaFile expired, CancellationToken cancellationToken)
    {
        var deleted = await db.MediaFiles
            .Where(file => file.Id == expired.Id && file.UnreferencedSince == expired.UnreferencedSince)
            .ExecuteDeleteAsync(cancellationToken);
        if (deleted > 0)
        {
            await storage.DeleteAsync(expired.BlobPath, cancellationToken);
        }
    }
}
