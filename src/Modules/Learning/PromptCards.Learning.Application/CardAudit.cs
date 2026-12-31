using System.Text.Json;
using System.Text.Json.Nodes;

using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.Entities;
using PromptCards.Learning.Domain.ValueObjects;

namespace PromptCards.Learning.Application;

internal static class CardAudit
{
    public static JsonObject Describe(Card card)
    {
        var fields = card.Fields;
        var description = new JsonObject
        {
            ["deckId"] = card.DeckId.Value,
            ["type"] = WireName.Of(card.Type),
            ["front"] = fields.Front,
            ["back"] = fields.Back,
            ["text"] = fields.Text,
            ["extra"] = fields.Extra,
            ["addReverse"] = fields.AddReverse ? true : null,
            ["tags"] = JsonSerializer.SerializeToNode(card.Tags.Select(tag => tag.Tag.Value).Order(StringComparer.Ordinal)),
        };

        return new JsonObject(description.Where(member => member.Value is not null).Select(Copy));
    }

    public static AuditEntry Created(Card card, DateTimeOffset now) => Entry(card, AuditAction.Created, null, Describe(card), now);

    public static AuditEntry Deleted(Card card, DateTimeOffset now) => Entry(card, AuditAction.Deleted, Describe(card), null, now);

    private static AuditEntry Entry(Card card, AuditAction action, JsonObject? before, JsonObject? after, DateTimeOffset now)
    {
        var diff = new JsonObject();
        if (before is not null)
        {
            diff["before"] = before;
        }

        if (after is not null)
        {
            diff["after"] = after;
        }

        return new AuditEntry(AuditEntryId.New())
        {
            UserId = card.UserId,
            ActorType = AuditActorType.User,
            Action = action,
            EntityType = AuditedEntityType.Card,
            EntityId = AuditedEntityId.Create(card.Id.Value).Value,
            DiffJson = diff.ToJsonString(),
            At = now,
        };
    }

    private static KeyValuePair<string, JsonNode?> Copy(KeyValuePair<string, JsonNode?> member) =>
        KeyValuePair.Create(member.Key, member.Value?.DeepClone());
}
