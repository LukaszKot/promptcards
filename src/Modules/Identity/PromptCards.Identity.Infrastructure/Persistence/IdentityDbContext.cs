using Microsoft.EntityFrameworkCore;

using PromptCards.Identity.Application;
using PromptCards.Identity.Domain;
using PromptCards.Messaging;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Identity.Infrastructure.Persistence;

public sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options, UserContext userContext)
    : DbContext(options), IIdentityDbContext
{
    public const string Schema = "identity";

    public DbSet<User> Users => Set<User>();

    private UserId CurrentUserId => userContext.Id;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<User>(user =>
        {
            user.ToTable("Users");
            user.HasKey(u => u.Id);
            user.Property(u => u.Id).HasConversion(id => id.Value, value => new UserId(value)).ValueGeneratedNever();
            user.Property(u => u.DisplayName).HasMaxLength(256);
            user.Property(u => u.TimeZone)
                .HasConversion(timeZone => timeZone.Name, name => IanaTimeZone.Create(name).Value)
                .HasMaxLength(64);
            user.Property(u => u.DayStartHour).HasConversion(hour => hour.Value, value => DayStartHour.Create(value).Value);
            user.HasQueryFilter("User", u => u.Id == CurrentUserId);
            user.Ignore(u => u.DomainEvents);
        });
        modelBuilder.ApplyOutbox();
    }
}
