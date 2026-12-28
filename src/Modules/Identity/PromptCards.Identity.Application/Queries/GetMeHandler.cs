using Mediator;

using Microsoft.EntityFrameworkCore;

using PromptCards.Identity.Contracts;

namespace PromptCards.Identity.Application.Queries;

public sealed class GetMeHandler(IIdentityDbContext db) : IQueryHandler<GetMeQuery, Me>
{
    public async ValueTask<Me> Handle(GetMeQuery query, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking().SingleAsync(cancellationToken);

        return new Me(user.Id.Value, user.DisplayName?.Value, user.TimeZone.Name, user.DayStartHour.Value);
    }
}
