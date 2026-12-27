using Microsoft.EntityFrameworkCore;

using PromptCards.Identity.Application;
using PromptCards.Identity.Domain;
using PromptCards.Messaging;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Identity.Infrastructure.Persistence;

public sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options) : DbContext(options), IIdentityDbContext
{
    public const string Schema = "identity";

    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<User>(user =>
        {
            user.ToTable("Users");
            user.HasKey(u => u.Id);
            user.Property(u => u.Id).HasConversion(id => id.Value, value => new UserId(value)).ValueGeneratedNever();
            user.Property(u => u.DisplayName).HasMaxLength(256);
            user.Property(u => u.TimeZone).HasMaxLength(64);
            user.Ignore(u => u.DomainEvents);
        });
        modelBuilder.ApplyOutbox();
    }
}
