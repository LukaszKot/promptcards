using Microsoft.EntityFrameworkCore;

using PromptCards.Identity.Domain;
using PromptCards.SharedKernel.Results;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Identity.Application;

public sealed class UserService(IIdentityDbContext db, UserContext user, TimeProvider timeProvider)
{
    public async Task ProvisionAsync(string? displayName, CancellationToken cancellationToken)
    {
        if (await db.Users.AnyAsync(cancellationToken))
        {
            return;
        }

        db.Users.Add(User.Create(user.Id, displayName, timeProvider.GetUtcNow()));
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<User> GetAsync(CancellationToken cancellationToken) => db.Users.SingleAsync(cancellationToken);

    public async Task<Result> ChangeTimeZoneAsync(string? timeZone, CancellationToken cancellationToken)
    {
        var current = await GetAsync(cancellationToken);
        var result = current.ChangeTimeZone(timeZone);
        if (result.IsSuccess)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return result;
    }
}
