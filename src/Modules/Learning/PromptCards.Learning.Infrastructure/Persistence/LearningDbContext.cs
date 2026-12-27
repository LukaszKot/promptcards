using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Application;
using PromptCards.Learning.Domain;
using PromptCards.Messaging;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Infrastructure.Persistence;

public sealed class LearningDbContext(DbContextOptions<LearningDbContext> options) : DbContext(options), ILearningDbContext
{
    public const string Schema = "learning";

    public DbSet<Deck> Decks => Set<Deck>();

    public DbSet<Preset> Presets => Set<Preset>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<Preset>(preset =>
        {
            preset.ToTable("Presets");
            preset.HasKey(p => p.Id);
            preset.Property(p => p.Id).ValueGeneratedNever();
            preset.Property(p => p.UserId).HasConversion(id => id.Value, value => new UserId(value));
            preset.Property(p => p.Name).HasMaxLength(200);
            preset.HasIndex(p => p.UserId);
            preset.Ignore(p => p.DomainEvents);
        });
        modelBuilder.Entity<Deck>(deck =>
        {
            deck.ToTable("Decks");
            deck.HasKey(d => d.Id);
            deck.Property(d => d.Id).ValueGeneratedNever();
            deck.Property(d => d.UserId).HasConversion(id => id.Value, value => new UserId(value));
            deck.Property(d => d.Name).HasMaxLength(200);
            deck.HasOne<Preset>().WithMany().HasForeignKey(d => d.PresetId).OnDelete(DeleteBehavior.Restrict);
            deck.HasIndex(d => d.UserId);
            deck.Ignore(d => d.DomainEvents);
        });
        modelBuilder.ApplyInbox();
    }
}
