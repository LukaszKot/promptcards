using System.Text.Json;

using PromptCards.SharedKernel.Messaging;

namespace PromptCards.Messaging.Outbox;

public sealed class OutboxMessage
{
    private OutboxMessage(Guid id, string type, string payload, Guid? userId, DateTimeOffset occurredAt)
    {
        Id = id;
        Type = type;
        Payload = payload;
        UserId = userId;
        OccurredAt = occurredAt;
    }

    public Guid Id { get; private set; }

    public string Type { get; private set; }

    public string Payload { get; private set; }

    public Guid? UserId { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public int Attempts { get; private set; }

    internal static OutboxMessage From(IIntegrationEvent integrationEvent, DateTimeOffset occurredAt)
    {
        var eventType = integrationEvent.GetType();

        return new OutboxMessage(
            Guid.CreateVersion7(occurredAt),
            IntegrationEventTypes.NameOf(eventType),
            JsonSerializer.Serialize(integrationEvent, eventType, IntegrationEventTypes.JsonOptions),
            integrationEvent.UserId,
            occurredAt);
    }

    internal void MarkSent(DateTimeOffset sentAt)
    {
        Attempts++;
        SentAt = sentAt;
    }

    internal void RecordFailedAttempt() => Attempts++;
}
