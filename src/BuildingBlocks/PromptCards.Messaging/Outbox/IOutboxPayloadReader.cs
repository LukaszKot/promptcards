namespace PromptCards.Messaging.Outbox;

public interface IOutboxPayloadReader
{
    Task<string?> FindAsync(Guid messageId, CancellationToken cancellationToken);
}
