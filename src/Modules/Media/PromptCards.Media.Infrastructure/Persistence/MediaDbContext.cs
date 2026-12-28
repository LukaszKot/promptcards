using Microsoft.EntityFrameworkCore;

using PromptCards.Media.Application;
using PromptCards.Media.Domain.Aggregates;
using PromptCards.Media.Domain.ValueObjects;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Media.Infrastructure.Persistence;

public sealed class MediaDbContext(DbContextOptions<MediaDbContext> options, UserContext userContext)
    : DbContext(options), IMediaDbContext
{
    public const string Schema = "media";

    public DbSet<MediaFile> MediaFiles => Set<MediaFile>();

    private UserId CurrentUserId => userContext.Id;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<MediaFile>(media =>
        {
            media.ToTable("Media");
            media.HasKey(m => m.Id);
            media.Property(m => m.Id).HasConversion(id => id.Value, value => MediaFileId.Create(value).Value).ValueGeneratedNever();
            media.Property(m => m.UserId).HasConversion(id => id.Value, value => new UserId(value));
            media.Property(m => m.Sha256).HasMaxLength(32).IsFixedLength();
            media.Property(m => m.Mime).HasMaxLength(100);
            media.Property(m => m.BlobPath).HasMaxLength(400);
            media.HasIndex(m => new { m.UserId, m.Sha256 }).IsUnique();
            media.HasQueryFilter("User", m => m.UserId == CurrentUserId);
            media.Ignore(m => m.DomainEvents);
        });
    }
}
