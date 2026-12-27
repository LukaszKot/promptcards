using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace PromptCards.Messaging.Outbox;

public sealed partial class OutboxPublisher<TContext>(
    IServiceScopeFactory scopeFactory,
    IMessageSender sender,
    TimeProvider timeProvider,
    ILogger<OutboxPublisher<TContext>> logger)
    where TContext : DbContext
{
    public const int BatchSize = 50;

    public async Task<PublishResult> PublishPendingAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();

        var pending = await context.Set<OutboxMessage>()
            .Where(message => message.SentAt == null)
            .OrderBy(message => message.OccurredAt)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        var sent = 0;
        var failed = 0;
        foreach (var message in pending)
        {
            if (await TrySendAsync(message, cancellationToken))
            {
                message.MarkSent(timeProvider.GetUtcNow());
                sent++;
            }
            else
            {
                message.RecordFailedAttempt();
                failed++;
            }

            await context.SaveChangesAsync(cancellationToken);
        }

        return new PublishResult(sent, failed);
    }

    private async Task<bool> TrySendAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        try
        {
            await sender.SendAsync(message, cancellationToken);
            return true;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogSendFailed(exception, message.Id, message.Type, typeof(TContext).Name);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sending outbox message {MessageId} ({Type}) from {Context} failed; it is retried.")]
    private partial void LogSendFailed(Exception exception, Guid messageId, string type, string context);
}
