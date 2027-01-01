using Mediator;

using Microsoft.EntityFrameworkCore;

using PromptCards.Media.Contracts;

namespace PromptCards.Media.Application.Queries;

public sealed class GetMediaOwnersHandler(IMediaDbContext db) : IQueryHandler<GetMediaOwnersQuery, IReadOnlyList<Guid>>
{
    public async ValueTask<IReadOnlyList<Guid>> Handle(GetMediaOwnersQuery query, CancellationToken cancellationToken)
    {
        var owners = await db.MediaFiles.IgnoreQueryFilters(["User"]).Select(media => media.UserId).Distinct().ToListAsync(cancellationToken);

        return [.. owners.Select(owner => owner.Value)];
    }
}
