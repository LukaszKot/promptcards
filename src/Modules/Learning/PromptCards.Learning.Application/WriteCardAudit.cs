using System.Text.Json;
using System.Text.Json.Nodes;

using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.Entities;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Messaging;
using PromptCards.SharedKernel.Results;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Application;

public sealed class WriteCardAudit(ILearningDbContext db, UserContext user)
    : IIntegrationEventHandler<CardCreatedEvent>, IIntegrationEventHandler<CardUpdatedEvent>, IIntegrationEventHandler<CardDeletedEvent>
{
    public Task<Result> HandleAsync(CardCreatedEvent created, CancellationToken cancellationToken) =>
        AddAsync(created.CardId, AuditAction.Created, null, Describe(created.Card), created.OccurredAt);

    public Task<Result> HandleAsync(CardUpdatedEvent updated, CancellationToken cancellationToken)
    {
        var (before, after) = (Describe(updated.Before), Describe(updated.After));

        return AddAsync(updated.CardId, AuditAction.Updated, Except(before, after), Except(after, before), updated.OccurredAt);
    }

    public Task<Result> HandleAsync(CardDeletedEvent deleted, CancellationToken cancellationToken) =>
        AddAsync(deleted.CardId, AuditAction.Deleted, Describe(deleted.Card), null, deleted.OccurredAt);

    private Task<Result> AddAsync(Guid cardId, AuditAction action, JsonObject? before, JsonObject? after, DateTimeOffset at) =>
        Task.FromResult<Result>(AuditedEntityId.Create(cardId).OnSuccess(id =>
        {
            db.AuditEntries.Add(new AuditEntry(AuditEntryId.New())
            {
                UserId = user.Id,
                ActorType = AuditActorType.User,
                Action = action,
                EntityType = AuditedEntityType.Card,
                EntityId = id,
                DiffJson = WithoutNulls(new JsonObject { ["before"] = before, ["after"] = after }).ToJsonString(),
                At = at,
            });
        }));

    private static JsonObject Describe(CardVersion card) => WithoutNulls(new JsonObject
    {
        ["deckId"] = card.DeckId,
        ["type"] = card.Type,
        ["front"] = card.Fields.Front,
        ["back"] = card.Fields.Back,
        ["text"] = card.Fields.Text,
        ["extra"] = card.Fields.Extra,
        ["addReverse"] = card.Fields.AddReverse ? true : null,
        ["tags"] = JsonSerializer.SerializeToNode(card.Tags.Order(StringComparer.Ordinal)),
    });

    private static JsonObject Except(JsonObject description, JsonObject other) =>
        Where(description, member => !JsonNode.DeepEquals(member.Value, other[member.Key]));

    private static JsonObject WithoutNulls(JsonObject description) => Where(description, member => member.Value is not null);

    private static JsonObject Where(JsonObject description, Func<KeyValuePair<string, JsonNode?>, bool> predicate) =>
        new(description.Where(predicate).Select(member => KeyValuePair.Create(member.Key, member.Value?.DeepClone())));
}
