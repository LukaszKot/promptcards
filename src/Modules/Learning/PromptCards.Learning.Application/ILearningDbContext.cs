using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.Entities;
using PromptCards.SharedKernel.Persistence;

namespace PromptCards.Learning.Application;

public interface ILearningDbContext : IUnitOfWork
{
    DbSet<Deck> Decks { get; }

    DbSet<Preset> Presets { get; }

    DbSet<Card> Cards { get; }

    DbSet<Prompt> Prompts { get; }

    DbSet<AuditEntry> AuditEntries { get; }

    IQueryable<ReviewEvent> ReviewEvents { get; }

    void Append(params IEnumerable<ReviewEvent> reviewEvents);

    void Remove(ReviewEvent reviewEvent);
}
