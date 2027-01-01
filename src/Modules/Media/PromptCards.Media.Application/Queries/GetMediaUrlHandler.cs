using Mediator;

using Microsoft.EntityFrameworkCore;

using PromptCards.Media.Contracts;
using PromptCards.Media.Domain.ValueObjects;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Media.Application.Queries;

public sealed class GetMediaUrlHandler(IMediaDbContext db, IMediaStorage storage) : IQueryHandler<GetMediaUrlQuery, Result<Uri>>
{
    public static readonly Error NotFoundError = new("media.not-found", "The media file doesn't exist.", ErrorType.NotFound);

    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    public async ValueTask<Result<Uri>> Handle(GetMediaUrlQuery query, CancellationToken cancellationToken) =>
        await MediaFileId.Create(query.Id).OnSuccessAsync(async Task<Result<Uri>> (id) =>
            await db.MediaFiles.Where(media => media.Id == id).Select(media => media.BlobPath).SingleOrDefaultAsync(cancellationToken) is { } path
                ? await storage.GetReadUrlAsync(path, Lifetime, cancellationToken)
                : NotFoundError);
}
