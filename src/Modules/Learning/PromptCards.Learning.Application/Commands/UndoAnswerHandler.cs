using Mediator;

using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.Entities;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Application.Commands;

public sealed class UndoAnswerHandler(ILearningDbContext db, TimeProvider timeProvider) : ICommandHandler<UndoAnswerCommand, Result>
{
    public static readonly Error NotLatestError = new(
        "answer.not-latest", "Only the latest change to a prompt can be undone.", ErrorType.Conflict);

    public async ValueTask<Result> Handle(UndoAnswerCommand command, CancellationToken cancellationToken) =>
        await ClientEventId.Create(command.ClientEventId).OnSuccessAsync(id => UndoAsync(id, cancellationToken));

    private async Task<Result<ClientEventId>> UndoAsync(ClientEventId id, CancellationToken cancellationToken)
    {
        if (await db.ReviewEvents.SingleOrDefaultAsync(found => found.ClientEventId == id, cancellationToken) is not { } answer)
        {
            return id;
        }

        if (answer.Kind != ReviewKind.Stale)
        {
            if (await GetLatestAsync(answer.PromptId, cancellationToken) != answer.Id)
            {
                return NotLatestError;
            }

            await RestoreAsync(answer, cancellationToken);
        }

        db.Remove(answer);

        return id;
    }

    private async Task RestoreAsync(ReviewEvent answer, CancellationToken cancellationToken)
    {
        var prompt = await db.Prompts.IgnoreQueryFilters(["SoftDelete"]).SingleAsync(found => found.Id == answer.PromptId, cancellationToken);
        prompt.Undo(answer);
        if (answer.Reason == ReviewReason.Leech)
        {
            var card = await db.Cards.IgnoreQueryFilters(["SoftDelete"])
                .Include(found => found.Tags)
                .SingleAsync(found => found.Id == prompt.CardId, cancellationToken);
            card.RemoveTag(Tag.Leech, timeProvider.GetUtcNow());
        }
    }

    private Task<ReviewEventId> GetLatestAsync(PromptId promptId, CancellationToken cancellationToken) =>
        db.ReviewEvents
            .Where(applied => applied.PromptId == promptId && applied.Kind != ReviewKind.Stale)
            .OrderByDescending(applied => applied.ContentVersion)
            .ThenBy(applied => applied.Kind == ReviewKind.Reset)
            .ThenByDescending(applied => applied.AnsweredAt)
            .ThenByDescending(applied => applied.ReceivedAt)
            .Select(applied => applied.Id)
            .FirstAsync(cancellationToken);
}
