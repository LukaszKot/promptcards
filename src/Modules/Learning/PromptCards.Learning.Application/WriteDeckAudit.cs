using System.Text.Json.Nodes;

using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Messaging;
using PromptCards.SharedKernel.Results;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Application;

public sealed class WriteDeckAudit(ILearningDbContext db, UserContext user)
    : IIntegrationEventHandler<DeckCreatedEvent>, IIntegrationEventHandler<DeckUpdatedEvent>, IIntegrationEventHandler<DeckDeletedEvent>
{
    public Task<Result> HandleAsync(DeckCreatedEvent created, CancellationToken cancellationToken) =>
        db.AddAuditAsync(user.Id, AuditedEntityType.Deck, created.DeckId, AuditAction.Created, null, Describe(created.Deck), created.OccurredAt);

    public Task<Result> HandleAsync(DeckUpdatedEvent updated, CancellationToken cancellationToken) =>
        db.AddAuditAsync(
            user.Id, AuditedEntityType.Deck, updated.DeckId, AuditAction.Updated, Describe(updated.Before), Describe(updated.After), updated.OccurredAt);

    public Task<Result> HandleAsync(DeckDeletedEvent deleted, CancellationToken cancellationToken) =>
        db.AddAuditAsync(
            user.Id, AuditedEntityType.Deck, deleted.DeckId, AuditAction.Deleted, Describe(deleted.Deck), null, deleted.OccurredAt, deleted.Cards);

    private static JsonObject Describe(DeckVersion deck) => new()
    {
        ["parentId"] = deck.ParentId,
        ["name"] = deck.Name,
        ["description"] = deck.Description,
        ["presetId"] = deck.PresetId,
    };
}
