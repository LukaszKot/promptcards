using System.Text.Json;
using System.Text.Json.Nodes;

using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Messaging;
using PromptCards.SharedKernel.Results;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Application;

public sealed class WriteCardAudit(ILearningDbContext db, UserContext user)
    : IIntegrationEventHandler<CardCreatedEvent>, IIntegrationEventHandler<CardUpdatedEvent>, IIntegrationEventHandler<CardDeletedEvent>
{
    public Task<Result> HandleAsync(CardCreatedEvent created, CancellationToken cancellationToken) =>
        db.AddAuditAsync(user.Id, AuditedEntityType.Card, created.CardId, AuditAction.Created, null, Describe(created.Card), created.OccurredAt);

    public Task<Result> HandleAsync(CardUpdatedEvent updated, CancellationToken cancellationToken) =>
        db.AddAuditAsync(
            user.Id, AuditedEntityType.Card, updated.CardId, AuditAction.Updated, Describe(updated.Before), Describe(updated.After), updated.OccurredAt);

    public Task<Result> HandleAsync(CardDeletedEvent deleted, CancellationToken cancellationToken) =>
        db.AddAuditAsync(user.Id, AuditedEntityType.Card, deleted.CardId, AuditAction.Deleted, Describe(deleted.Card), null, deleted.OccurredAt);

    private static JsonObject Describe(CardVersion card) => new()
    {
        ["deckId"] = card.DeckId,
        ["type"] = card.Type,
        ["front"] = card.Fields.Front,
        ["back"] = card.Fields.Back,
        ["text"] = card.Fields.Text,
        ["extra"] = card.Fields.Extra,
        ["addReverse"] = card.Fields.AddReverse ? true : null,
        ["tags"] = JsonSerializer.SerializeToNode(card.Tags.Order(StringComparer.Ordinal)),
    };
}
