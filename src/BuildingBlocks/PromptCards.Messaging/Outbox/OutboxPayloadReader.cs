using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace PromptCards.Messaging.Outbox;

internal sealed class OutboxPayloadReader<TContext>(IServiceScopeFactory scopeFactory) : IOutboxPayloadReader
    where TContext : DbContext
{
    public async Task<string?> FindAsync(Guid messageId, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<TContext>().Set<OutboxMessage>()
            .Where(message => message.Id == messageId)
            .Select(message => message.Payload)
            .SingleOrDefaultAsync(cancellationToken);
    }
}
