using Microsoft.EntityFrameworkCore;

using PromptCards.Identity.Domain.Aggregates;
using PromptCards.SharedKernel.Persistence;

namespace PromptCards.Identity.Application;

public interface IIdentityDbContext : IUnitOfWork
{
    DbSet<User> Users { get; }

    DbSet<McpClient> McpClients { get; }
}
