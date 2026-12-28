using PromptCards.Messaging.Outbox;

namespace PromptCards.Messaging.UnitTests;

internal sealed class FakeMessageSender : IMessageSender
{
    public List<OutboxMessage> Sent { get; } = [];

    public bool Fail { get; set; }

    public bool FailAfterSending { get; set; }

    public Task SendAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        if (Fail)
        {
            throw new InvalidOperationException("The broker is unavailable.");
        }

        Sent.Add(message);
        if (FailAfterSending)
        {
            throw new TimeoutException("The send succeeded but its acknowledgement was lost.");
        }

        return Task.CompletedTask;
    }
}
