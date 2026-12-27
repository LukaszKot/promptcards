using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace PromptCards.Messaging.Outbox;

internal sealed partial class OutboxPublisherService<TContext>(
    IServiceProvider services,
    OutboxSignal<TContext> signal,
    ILogger<OutboxPublisherService<TContext>> logger) : BackgroundService
    where TContext : DbContext
{
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (services.GetService<IMessageSender>() is null)
        {
            LogNotConfigured(typeof(TContext).Name);
            return;
        }

        var publisher = ActivatorUtilities.CreateInstance<OutboxPublisher<TContext>>(services);
        while (!stoppingToken.IsCancellationRequested)
        {
            bool batchWasFull;
            bool retry;
            try
            {
                var result = await publisher.PublishPendingAsync(stoppingToken);
                batchWasFull = result.Sent == OutboxPublisher<TContext>.BatchSize;
                retry = result.Failed > 0;
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                LogRunFailed(exception, typeof(TContext).Name);
                batchWasFull = false;
                retry = true;
            }

            if (!batchWasFull)
            {
                await signal.WaitAsync(retry ? RetryInterval : Timeout.InfiniteTimeSpan, stoppingToken);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Service Bus isn't configured, so the {Context} outbox isn't published.")]
    private partial void LogNotConfigured(string context);

    [LoggerMessage(Level = LogLevel.Error, Message = "Publishing the {Context} outbox failed; it is retried.")]
    private partial void LogRunFailed(Exception exception, string context);
}
