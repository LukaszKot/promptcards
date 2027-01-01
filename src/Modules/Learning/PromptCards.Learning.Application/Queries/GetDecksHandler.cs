using Mediator;

using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.Aggregates;

namespace PromptCards.Learning.Application.Queries;

public sealed class GetDecksHandler(ILearningDbContext db, StudyQueueLoader queueLoader) : IQueryHandler<GetDecksQuery, DecksResult>
{
    public async ValueTask<DecksResult> Handle(GetDecksQuery query, CancellationToken cancellationToken)
    {
        var tree = await db.GetDeckTreeAsync(cancellationToken);
        var presets = await db.Presets.AsNoTracking().ToDictionaryAsync(preset => preset.Id, cancellationToken);
        var queues = await queueLoader.LoadAsync(tree, presets, days: 1, cancellationToken);
        var totals = await db.Prompts
            .GroupBy(prompt => prompt.Card.DeckId)
            .Select(prompts => new { DeckId = prompts.Key, Count = prompts.Count() })
            .ToDictionaryAsync(total => total.DeckId, total => total.Count, cancellationToken);

        return new DecksResult([.. tree.InOrder().Select(Describe)]);

        DeckDetails Describe(Deck deck)
        {
            var counts = queues.Build(deck).Counts;
            var total = tree.GetSubtree(deck).Sum(item => totals.GetValueOrDefault(item.Id));

            return new DeckDetails(
                deck.Id.Value,
                deck.ParentId?.Value,
                deck.Name.Value,
                deck.Description,
                deck.PresetId.Value,
                presets[deck.PresetId].Name.Value,
                deck.IsDefault,
                new DeckCounts(counts.New, counts.Learning, counts.Review, total));
        }
    }
}
