using Microsoft.EntityFrameworkCore;

namespace PromptCards.Messaging.UnitTests.TestModules;

public sealed class WidgetsDbContext(DbContextOptions<WidgetsDbContext> options) : DbContext(options)
{
    public DbSet<Widget> Widgets => Set<Widget>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("widgets");
        modelBuilder.Entity<Widget>(widget =>
        {
            widget.HasKey(w => w.Id);
            widget.Property(w => w.Id).ValueGeneratedNever();
            widget.Ignore(w => w.DomainEvents);
        });
        modelBuilder.ApplyOutbox();
    }
}
