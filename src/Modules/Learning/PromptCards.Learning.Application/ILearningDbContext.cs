using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Domain;

namespace PromptCards.Learning.Application;

public interface ILearningDbContext
{
    DbSet<Deck> Decks { get; }

    DbSet<Preset> Presets { get; }
}
