using Azure.Messaging.ServiceBus;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using PromptCards.Messaging.Dispatch;

namespace PromptCards.Messaging.ServiceBus;

internal sealed partial class ServiceBusConsumer(
    ServiceBusClient client,
    ServiceBusOptions options,
    IntegrationEventDispatcher dispatcher,
    ILogger<ServiceBusConsumer> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var processor = client.CreateProcessor(options.QueueName, new ServiceBusProcessorOptions
        {
            AutoCompleteMessages = false,
            ReceiveMode = ServiceBusReceiveMode.PeekLock,
            MaxConcurrentCalls = 1,
        });
        processor.ProcessMessageAsync += ProcessAsync;
        processor.ProcessErrorAsync += args =>
        {
            LogProcessorError(args.Exception, args.EntityPath, args.ErrorSource.ToString());
            return Task.CompletedTask;
        };

        await processor.StartProcessingAsync(stoppingToken);
        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        finally
        {
            await processor.StopProcessingAsync(CancellationToken.None);
        }
    }

    private async Task ProcessAsync(ProcessMessageEventArgs args)
    {
        var message = args.Message;
        var incoming = new IncomingMessage(
            message.MessageId,
            message.Subject ?? string.Empty,
            message.ApplicationProperties.TryGetValue(ServiceBusProperties.UserId, out var userId)
                ? userId as string
                : null,
            message.Body.ToString(),
            message.ApplicationProperties.ContainsKey(ServiceBusProperties.PayloadInOutbox));

        var outcome = await dispatcher.DispatchAsync(incoming, args.CancellationToken);
        switch (outcome)
        {
            case DispatchOutcome.Completed:
                await args.CompleteMessageAsync(message, args.CancellationToken);
                break;
            case DispatchOutcome.Unsettled:
                LogLeftToLockExpiry(message.MessageId, message.DeliveryCount);
                break;
            case DispatchOutcome.DeadLettered:
                await args.DeadLetterMessageAsync(
                    message,
                    "Unreadable",
                    "The message ID, user ID or payload can't be read.",
                    args.CancellationToken);
                break;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Message {MessageId} failed on delivery {DeliveryCount}; it is retried when its lock expires.")]
    private partial void LogLeftToLockExpiry(string messageId, int deliveryCount);

    [LoggerMessage(Level = LogLevel.Error, Message = "The Service Bus processor for {EntityPath} reported an error from {ErrorSource}.")]
    private partial void LogProcessorError(Exception exception, string entityPath, string errorSource);
}
