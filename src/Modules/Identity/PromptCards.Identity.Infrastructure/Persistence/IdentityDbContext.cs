using Microsoft.EntityFrameworkCore;

using PromptCards.Identity.Application;
using PromptCards.Identity.Domain.Aggregates;
using PromptCards.Identity.Domain.ValueObjects;
using PromptCards.Messaging;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Identity.Infrastructure.Persistence;

public sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options, UserContext userContext)
    : DbContext(options), IIdentityDbContext
{
    public const string Schema = "identity";

    public DbSet<User> Users => Set<User>();

    public DbSet<McpClient> McpClients => Set<McpClient>();

    private UserId CurrentUserId => userContext.Id;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<User>(user =>
        {
            user.ToTable("Users");
            user.HasKey(u => u.Id);
            user.Property(u => u.Id).HasConversion(id => id.Value, value => new UserId(value)).ValueGeneratedNever();
            user.Property(u => u.DisplayName).HasConversion(value => value!.Value, value => DisplayName.Create(value).Value).HasMaxLength(DisplayName.MaxLength);
            user.Property(u => u.TimeZone)
                .HasConversion(timeZone => timeZone.Name, name => IanaTimeZone.Create(name).Value)
                .HasMaxLength(64);
            user.Property(u => u.DayStartHour).HasConversion(hour => hour.Value, value => DayStartHour.Create(value).Value);
            user.HasQueryFilter("User", u => u.Id == CurrentUserId);
            user.Ignore(u => u.DomainEvents);
        });
        modelBuilder.Entity<McpClient>(client =>
        {
            client.ToTable("McpClients");
            client.HasKey(c => c.Id);
            client.Property(c => c.Id).HasConversion(id => id.Value, value => McpClientId.Create(value).Value).ValueGeneratedNever();
            client.Property(c => c.UserId).HasConversion(id => id.Value, value => new UserId(value));
            client.Property(c => c.ClientId).HasConversion(id => id.Value, value => OAuthClientId.Create(value).Value).HasMaxLength(OAuthClientId.MaxLength);
            client.Property(c => c.Name).HasConversion(value => value!.Value, value => McpClientName.Create(value).Value).HasMaxLength(McpClientName.MaxLength);
            client.HasOne<User>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
            client.HasIndex(c => new { c.UserId, c.ClientId }).IsUnique();
            client.HasQueryFilter("User", c => c.UserId == CurrentUserId);
            client.Ignore(c => c.DomainEvents);
        });
        modelBuilder.ApplyOutbox();
    }
}
