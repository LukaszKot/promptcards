using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.Entities;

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
