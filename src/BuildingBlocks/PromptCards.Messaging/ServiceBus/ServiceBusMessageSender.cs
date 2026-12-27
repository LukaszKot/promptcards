using Azure.Messaging.ServiceBus;

using PromptCards.Messaging.Outbox;

namespace PromptCards.Messaging.ServiceBus;

internal sealed class ServiceBusMessageSender(ServiceBusClient client, ServiceBusOptions options)
    : IMessageSender, IAsyncDisposable
{
    private readonly ServiceBusSender _sender = client.CreateSender(options.QueueName);

    public Task SendAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        var serviceBusMessage = new ServiceBusMessage(BinaryData.FromString(message.Payload))
        {
            MessageId = message.Id.ToString(),
            Subject = message.Type,
            ContentType = ServiceBusProperties.JsonContentType,
        };
        if (message.UserId is { } userId)
        {
            serviceBusMessage.ApplicationProperties[ServiceBusProperties.UserId] = userId.ToString();
        }

        return _sender.SendMessageAsync(serviceBusMessage, cancellationToken);
    }

    public ValueTask DisposeAsync() => _sender.DisposeAsync();
}
