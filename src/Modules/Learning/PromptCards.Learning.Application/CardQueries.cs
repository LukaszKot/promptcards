using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Scheduling;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Application;

internal static class CardQueries
{
    public static readonly Error NotFoundError = new("card.not-found", "The card doesn't exist or is in Trash.", ErrorType.NotFound);

    public static readonly Error UnknownDeckError = new("deck.unknown", "The deck doesn't exist or is in Trash.");

    public static Task<Result<Card>> FindCardAsync(this ILearningDbContext db, Guid id, CancellationToken cancellationToken) =>
        CardId.Create(id).OnSuccessAsync(async Task<Result<Card>> (cardId) =>
            await db.Cards.Include(card => card.Tags).SingleOrDefaultAsync(card => card.Id == cardId, cancellationToken) is { } card
                ? card
                : NotFoundError);

    public static async Task<Guid?> FindDuplicateAsync(
        this ILearningDbContext db, CardContent content, Guid? editedCardId, CancellationToken cancellationToken)
    {
        var (type, hash) = content.DuplicateKey;
        var match = await db.Cards
            .Where(card => card.Type == type && card.FirstFieldHash == hash)
            .Select(card => card.Id)
            .SingleOrDefaultAsync(cancellationToken);

        return match?.Value == editedCardId ? null : match?.Value;
    }

    public static async Task<NewQueue> GetNewQueueAsync(this ILearningDbContext db, CancellationToken cancellationToken)
    {
        var positions = db.Prompts
            .Where(prompt => prompt.Schedule.State == PromptPhase.New)
            .Select(prompt => (int?)prompt.Schedule.NewPosition!.Value);

        return NewQueue.Around(await positions.MinAsync(cancellationToken), await positions.MaxAsync(cancellationToken));
    }
}
