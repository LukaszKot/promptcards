using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Application;
using PromptCards.Learning.Domain;
using PromptCards.Messaging;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Infrastructure.Persistence;

public sealed class LearningDbContext(DbContextOptions<LearningDbContext> options, UserContext userContext)
    : DbContext(options), ILearningDbContext
{
    public const string Schema = "learning";

    public DbSet<Deck> Decks => Set<Deck>();

    public DbSet<Preset> Presets => Set<Preset>();

    private UserId CurrentUserId => userContext.Id;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<Preset>(preset =>
        {
            preset.ToTable("Presets");
            preset.HasKey(p => p.Id);
            preset.Property(p => p.Id).HasConversion(id => id.Value, value => PresetId.Create(value).Value).ValueGeneratedNever();
            preset.Property(p => p.UserId).HasConversion(id => id.Value, value => new UserId(value));
            preset.Property(p => p.Name).HasMaxLength(200);
            preset.HasIndex(p => p.UserId);
            preset.HasQueryFilter("User", p => p.UserId == CurrentUserId);
            preset.Ignore(p => p.DomainEvents);
        });
        modelBuilder.Entity<Deck>(deck =>
        {
            deck.ToTable("Decks");
            deck.HasKey(d => d.Id);
            deck.Property(d => d.Id).HasConversion(id => id.Value, value => DeckId.Create(value).Value).ValueGeneratedNever();
            deck.Property(d => d.UserId).HasConversion(id => id.Value, value => new UserId(value));
            deck.Property(d => d.Name).HasMaxLength(200);
            deck.Property(d => d.PresetId).HasConversion(id => id.Value, value => PresetId.Create(value).Value);
            deck.HasOne<Preset>().WithMany().HasForeignKey(d => d.PresetId).OnDelete(DeleteBehavior.Restrict);
            deck.HasIndex(d => d.UserId);
            deck.HasQueryFilter("User", d => d.UserId == CurrentUserId);
            deck.HasQueryFilter("SoftDelete", d => d.DeletedAt == null);
            deck.Ignore(d => d.DomainEvents);
        });
        modelBuilder.ApplyInbox();
    }
}
