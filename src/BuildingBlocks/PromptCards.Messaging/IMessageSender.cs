using PromptCards.Messaging.Outbox;

namespace PromptCards.Messaging;

public interface IMessageSender
{
    Task SendAsync(OutboxMessage message, CancellationToken cancellationToken);
}
