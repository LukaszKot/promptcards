using Microsoft.EntityFrameworkCore;

namespace PromptCards.Messaging.UnitTests.TestModules;

public sealed class JournalDbContext(DbContextOptions<JournalDbContext> options) : DbContext(options)
{
    public DbSet<JournalEntry> Entries => Set<JournalEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("journal");
        modelBuilder.Entity<JournalEntry>().HasKey(entry => entry.Id);
        modelBuilder.ApplyInbox();
    }
}

public sealed record JournalEntry(Guid Id, string Handler, Guid WidgetId, Guid? UserId);
