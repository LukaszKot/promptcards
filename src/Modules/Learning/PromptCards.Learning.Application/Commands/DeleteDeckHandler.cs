using Mediator;

using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Application.Commands;

public sealed class DeleteDeckHandler(ILearningDbContext db, TimeProvider timeProvider)
    : ICommandHandler<DeleteDeckCommand, Result<DeletedDecks>>
{
    public async ValueTask<Result<DeletedDecks>> Handle(DeleteDeckCommand command, CancellationToken cancellationToken)
    {
        var tree = await db.GetDeckTreeAsync(cancellationToken);

        return await tree.FindDeck(command.Id)
            .OnSuccess(tree.GetDeletable)
            .OnSuccessAsync(decks => DeleteAsync(decks, cancellationToken));
    }

    private async Task<Result<DeletedDecks>> DeleteAsync(IReadOnlyList<Deck> decks, CancellationToken cancellationToken)
    {
        var ids = decks.Select(deck => deck.Id).ToList();
        var cards = await db.Cards.Where(card => ids.Contains(card.DeckId)).ToListAsync(cancellationToken);
        var counts = cards.CountBy(card => card.DeckId).ToDictionary();
        var now = timeProvider.GetUtcNow();
        cards.ForEach(card => card.DeleteWithDeck(now));
        decks.ToList().ForEach(deck => deck.Delete(counts.GetValueOrDefault(deck.Id), now));

        return new DeletedDecks(decks.Count, cards.Count);
    }
}
