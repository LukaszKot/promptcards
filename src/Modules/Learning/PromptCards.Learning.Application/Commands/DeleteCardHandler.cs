using Mediator;

using PromptCards.Learning.Contracts;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Application.Commands;

public sealed class DeleteCardHandler(ILearningDbContext db, TimeProvider timeProvider) : ICommandHandler<DeleteCardCommand, Result>
{
    public async ValueTask<Result> Handle(DeleteCardCommand command, CancellationToken cancellationToken) =>
        await db.FindCardAsync(command.Id, cancellationToken).OnSuccess(card =>
        {
            var now = timeProvider.GetUtcNow();
            card.Delete(now);
            db.AuditEntries.Add(CardAudit.Deleted(card, now));
        });
}
