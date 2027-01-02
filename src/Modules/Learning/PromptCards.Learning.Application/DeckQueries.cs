using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Application;

internal static class DeckQueries
{
    public static readonly Error NotFoundError = new("deck.not-found", "The deck doesn't exist or is in Trash.", ErrorType.NotFound);

    public static async Task<DeckTree> GetDeckTreeAsync(this ILearningDbContext db, CancellationToken cancellationToken) =>
        new(await db.Decks.ToListAsync(cancellationToken));

    public static IQueryable<Prompt> WhereBuried(this IQueryable<Prompt> prompts, DateTimeOffset now) =>
        prompts.Where(prompt => prompt.Overrides.BuriedUntil > now);

    public static Result<Deck> FindDeck(this DeckTree tree, Guid id) =>
        DeckId.Create(id).OnSuccess(deckId => tree.Find(deckId) is { } deck ? (Result<Deck>)deck : NotFoundError);
}
