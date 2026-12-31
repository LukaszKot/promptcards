using System.Text;

using Azure.Messaging.ServiceBus;

using PromptCards.Messaging.Outbox;

namespace PromptCards.Messaging.ServiceBus;

internal sealed class ServiceBusMessageSender(ServiceBusClient client, ServiceBusOptions options)
    : IMessageSender, IAsyncDisposable
{
    private const int MaxInlinePayloadBytes = 192 * 1024;

    private readonly ServiceBusSender _sender = client.CreateSender(options.QueueName);

    public Task SendAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        var isInline = Encoding.UTF8.GetByteCount(message.Payload) <= MaxInlinePayloadBytes;
        var serviceBusMessage = new ServiceBusMessage(isInline ? message.Payload : string.Empty)
        {
            MessageId = message.Id.ToString(),
            Subject = message.Type,
            ContentType = ServiceBusProperties.JsonContentType,
        };
        if (message.UserId is { } userId)
        {
            serviceBusMessage.ApplicationProperties[ServiceBusProperties.UserId] = userId.ToString();
        }

        if (!isInline)
        {
            serviceBusMessage.ApplicationProperties[ServiceBusProperties.PayloadInOutbox] = true;
        }

        return _sender.SendMessageAsync(serviceBusMessage, cancellationToken);
    }

    public ValueTask DisposeAsync() => _sender.DisposeAsync();
}
