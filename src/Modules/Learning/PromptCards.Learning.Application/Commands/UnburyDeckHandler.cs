using Mediator;

using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Application.Commands;

public sealed class UnburyDeckHandler(ILearningDbContext db, TimeProvider timeProvider) : ICommandHandler<UnburyDeckCommand, Result>
{
    public async ValueTask<Result> Handle(UnburyDeckCommand command, CancellationToken cancellationToken)
    {
        var tree = await db.GetDeckTreeAsync(cancellationToken);

        return await tree.FindDeck(command.Id).OnSuccessAsync(async Task<Result<Deck>> (deck) =>
        {
            var deckIds = tree.GetSubtree(deck).Select(item => item.Id).ToList();
            var now = timeProvider.GetUtcNow();
            var prompts = await db.Prompts.WhereBuried(now)
                .Where(prompt => deckIds.Contains(prompt.Card.DeckId))
                .ToListAsync(cancellationToken);
            db.Append(prompts.Select(prompt => prompt.Unbury(now)));

            return deck;
        });
    }
}
