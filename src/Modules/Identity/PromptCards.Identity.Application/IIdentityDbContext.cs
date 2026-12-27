using Microsoft.EntityFrameworkCore;

using PromptCards.Identity.Domain;

namespace PromptCards.Identity.Application;

public interface IIdentityDbContext
{
    DbSet<User> Users { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
