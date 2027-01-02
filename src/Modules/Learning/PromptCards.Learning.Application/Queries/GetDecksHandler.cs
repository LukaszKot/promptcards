using Mediator;

using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;

namespace PromptCards.Learning.Application.Queries;

public sealed class GetDecksHandler(ILearningDbContext db, StudyQueueLoader queueLoader, TimeProvider timeProvider)
    : IQueryHandler<GetDecksQuery, DecksResult>
{
    public async ValueTask<DecksResult> Handle(GetDecksQuery query, CancellationToken cancellationToken)
    {
        var tree = await db.GetDeckTreeAsync(cancellationToken);
        var presets = await db.Presets.AsNoTracking().ToDictionaryAsync(preset => preset.Id, cancellationToken);
        var queues = await queueLoader.LoadAsync(tree, presets, days: 1, cancellationToken);
        var totals = await CountByDeckAsync(db.Prompts, cancellationToken);
        var buried = await CountByDeckAsync(db.Prompts.WhereBuried(timeProvider.GetUtcNow()), cancellationToken);

        return new DecksResult([.. tree.InOrder().Select(Describe)]);

        DeckDetails Describe(Deck deck)
        {
            var counts = queues.Build(deck).Counts;
            var subtree = tree.GetSubtree(deck);

            return new DeckDetails(
                deck.Id.Value,
                deck.ParentId?.Value,
                deck.Name.Value,
                deck.Description,
                deck.PresetId.Value,
                presets[deck.PresetId].Name.Value,
                deck.IsDefault,
                new DeckCounts(
                    counts.New,
                    counts.Learning,
                    counts.Review,
                    subtree.Sum(item => totals.GetValueOrDefault(item.Id)),
                    subtree.Sum(item => buried.GetValueOrDefault(item.Id))));
        }
    }

    private static Task<Dictionary<DeckId, int>> CountByDeckAsync(IQueryable<Prompt> prompts, CancellationToken cancellationToken) =>
        prompts
            .GroupBy(prompt => prompt.Card.DeckId)
            .Select(deck => new { DeckId = deck.Key, Count = deck.Count() })
            .ToDictionaryAsync(deck => deck.DeckId, deck => deck.Count, cancellationToken);
}
