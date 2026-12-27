using System.Text.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using PromptCards.Messaging.Inbox;
using PromptCards.SharedKernel.Messaging;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Messaging.Dispatch;

internal sealed class IntegrationEventHandlerRegistration<TEvent, THandler, TContext> : IntegrationEventHandlerRegistration
    where TEvent : IIntegrationEvent<TEvent>
    where THandler : IIntegrationEventHandler<TEvent>
    where TContext : DbContext
{
    internal override string EventType => TEvent.EventType;

    internal override string HandlerName { get; } = typeof(THandler).FullName!;

    internal override object? Read(string payload)
    {
        try
        {
            return JsonSerializer.Deserialize<TEvent>(payload, IntegrationEventTypes.JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal override Task<Result> HandleAsync(
        IServiceProvider services,
        Guid messageId,
        object integrationEvent,
        CancellationToken cancellationToken)
    {
        var context = services.GetRequiredService<TContext>();
        var handler = services.GetRequiredService<THandler>();
        var timeProvider = services.GetRequiredService<TimeProvider>();
        var handlerName = HandlerName;

        return context.Database.CreateExecutionStrategy().ExecuteAsync(
            async token =>
            {
                context.ChangeTracker.Clear();
                await using var transaction = await context.Database.BeginTransactionAsync(token);

                var alreadyHandled = await context.Set<InboxMessage>()
                    .AnyAsync(message => message.MessageId == messageId && message.Handler == handlerName, token);
                if (alreadyHandled)
                {
                    return Result.Success();
                }

                var result = await handler.HandleAsync((TEvent)integrationEvent, token);
                if (result.IsFailure)
                {
                    return result;
                }

                context.Set<InboxMessage>().Add(new InboxMessage(messageId, handlerName, timeProvider.GetUtcNow()));
                await context.SaveChangesAsync(token);
                await transaction.CommitAsync(token);

                return result;
            },
            cancellationToken);
    }
}
