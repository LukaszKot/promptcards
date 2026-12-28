using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Domain;

namespace PromptCards.Learning.Application;

public interface ILearningDbContext
{
    DbSet<Deck> Decks { get; }

    DbSet<Preset> Presets { get; }

    DbSet<Card> Cards { get; }

    DbSet<Prompt> Prompts { get; }

    DbSet<AuditEntry> AuditEntries { get; }

    IQueryable<ReviewEvent> ReviewEvents { get; }

    void Append(ReviewEvent reviewEvent);
}
