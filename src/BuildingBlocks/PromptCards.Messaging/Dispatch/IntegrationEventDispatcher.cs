using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using PromptCards.Messaging.Outbox;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Messaging.Dispatch;

public sealed partial class IntegrationEventDispatcher(
    IEnumerable<IntegrationEventHandlerRegistration> registrations,
    IEnumerable<IOutboxPayloadReader> outboxes,
    IServiceScopeFactory scopeFactory,
    ILogger<IntegrationEventDispatcher> logger)
{
    private readonly IntegrationEventHandlerRegistration[] _registrations = registrations.ToArray();

    public async Task<DispatchOutcome> DispatchAsync(IncomingMessage message, CancellationToken cancellationToken)
    {
        var handlers = _registrations.Where(registration => registration.EventType == message.Type).ToArray();
        if (handlers.Length == 0)
        {
            LogNoHandler(message.Type, message.MessageId);
            return DispatchOutcome.Unsettled;
        }

        if (!Guid.TryParse(message.MessageId, out var messageId))
        {
            LogUnreadable(message.Type, message.MessageId, "message ID");
            return DispatchOutcome.DeadLettered;
        }

        UserId? user = null;
        if (message.UserId is not null)
        {
            if (!Guid.TryParse(message.UserId, out var userId) || userId == Guid.Empty)
            {
                LogUnreadable(message.Type, message.MessageId, "user ID");
                return DispatchOutcome.DeadLettered;
            }

            user = new UserId(userId);
        }

        string? payload;
        try
        {
            payload = message.PayloadInOutbox ? await FindInOutboxesAsync(messageId, cancellationToken) : message.Payload;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogOutboxUnavailable(exception, messageId, message.Type);
            return DispatchOutcome.Unsettled;
        }

        var events = new object[handlers.Length];
        for (var i = 0; i < handlers.Length; i++)
        {
            if (payload is null || handlers[i].Read(payload) is not { } integrationEvent)
            {
                LogUnreadable(message.Type, message.MessageId, "payload");
                return DispatchOutcome.DeadLettered;
            }

            events[i] = integrationEvent;
        }

        var allSucceeded = true;
        for (var i = 0; i < handlers.Length; i++)
        {
            allSucceeded &= await RunAsync(handlers[i], messageId, events[i], user, cancellationToken);
        }

        return allSucceeded ? DispatchOutcome.Completed : DispatchOutcome.Unsettled;
    }

    private async Task<string?> FindInOutboxesAsync(Guid messageId, CancellationToken cancellationToken) =>
        await outboxes.ToAsyncEnumerable()
            .Select(async (IOutboxPayloadReader outbox, CancellationToken token) => await outbox.FindAsync(messageId, token))
            .FirstOrDefaultAsync(payload => payload is not null, cancellationToken);

    private async Task<bool> RunAsync(
        IntegrationEventHandlerRegistration handler,
        Guid messageId,
        object integrationEvent,
        UserId? user,
        CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        if (user is not null)
        {
            scope.ServiceProvider.GetRequiredService<UserContext>().Set(user);
        }

        try
        {
            var result = await handler.HandleAsync(scope.ServiceProvider, messageId, integrationEvent, cancellationToken);
            if (result.IsFailure)
            {
                LogHandlerFailed(handler.HandlerName, messageId, result.Error.Code, result.Error.Message);
            }

            return result.IsSuccess;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogHandlerThrew(exception, handler.HandlerName, messageId);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "No handler is registered for {Type}; message {MessageId} is left in the queue.")]
    private partial void LogNoHandler(string type, string messageId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Message {MessageId} ({Type}) has an unreadable {Part}; it is dead-lettered.")]
    private partial void LogUnreadable(string type, string messageId, string part);

    [LoggerMessage(Level = LogLevel.Error, Message = "Reading the payload of message {MessageId} ({Type}) from the outbox failed; it is retried.")]
    private partial void LogOutboxUnavailable(Exception exception, Guid messageId, string type);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Handler} failed on message {MessageId}: {Code} {Description}")]
    private partial void LogHandlerFailed(string handler, Guid messageId, string code, string description);

    [LoggerMessage(Level = LogLevel.Error, Message = "{Handler} threw on message {MessageId}.")]
    private partial void LogHandlerThrew(Exception exception, string handler, Guid messageId);
}
