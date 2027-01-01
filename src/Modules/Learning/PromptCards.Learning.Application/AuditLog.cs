using System.Text.Json.Nodes;

using PromptCards.Learning.Domain.Entities;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Results;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Application;

internal static class AuditLog
{
    public static Task<Result> AddAuditAsync(
        this ILearningDbContext db,
        UserId userId,
        AuditedEntityType entityType,
        Guid entityId,
        AuditAction action,
        JsonObject? before,
        JsonObject? after,
        DateTimeOffset at,
        int? cards = null) =>
        Task.FromResult<Result>(AuditedEntityId.Create(entityId).OnSuccess(id =>
        {
            db.AuditEntries.Add(new AuditEntry(AuditEntryId.New())
            {
                UserId = userId,
                ActorType = AuditActorType.User,
                Action = action,
                EntityType = entityType,
                EntityId = id,
                DiffJson = WithoutNulls(new JsonObject
                {
                    ["before"] = Except(before, after),
                    ["after"] = Except(after, before),
                    ["cards"] = cards,
                }).ToJsonString(),
                At = at,
            });
        }));

    private static JsonObject? Except(JsonObject? description, JsonObject? other) =>
        description is null ? null
        : other is null ? WithoutNulls(description)
        : WithoutNulls(Where(description, member => !JsonNode.DeepEquals(member.Value, other[member.Key])));

    private static JsonObject WithoutNulls(JsonObject description) => Where(description, member => member.Value is not null);

    private static JsonObject Where(JsonObject description, Func<KeyValuePair<string, JsonNode?>, bool> predicate) =>
        new(description.Where(predicate).Select(member => KeyValuePair.Create(member.Key, member.Value?.DeepClone())));
}
