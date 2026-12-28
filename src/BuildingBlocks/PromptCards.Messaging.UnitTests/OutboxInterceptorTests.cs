using System.Text.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using PromptCards.Messaging.Outbox;
using PromptCards.Messaging.UnitTests.TestModules;

namespace PromptCards.Messaging.UnitTests;

public class OutboxInterceptorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Saving_an_aggregate_writes_its_mapped_events_to_the_outbox()
    {
        await using var services = InMemoryTestModules.Create();
        var userId = Guid.NewGuid();

        var widget = await services.SaveWidgetAsync(userId, Now);

        var message = Assert.Single(await services.WidgetsAsync(context => context.Set<OutboxMessage>().ToListAsync()));
        Assert.Equal(WidgetCreatedEvent.EventType, message.Type);
        Assert.Equal(userId, message.UserId);
        Assert.Equal(Now, message.OccurredAt);
        Assert.Null(message.SentAt);
        Assert.Equal(
            new WidgetCreatedEvent(widget.Id, userId),
            JsonSerializer.Deserialize<WidgetCreatedEvent>(message.Payload, JsonSerializerOptions.Web));
    }

    [Fact]
    public async Task Saving_clears_the_domain_events_so_they_are_written_once()
    {
        await using var services = InMemoryTestModules.Create();
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<WidgetsDbContext>();
        var widget = Widget.Create(Guid.NewGuid(), Now);
        context.Widgets.Add(widget);

        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.Empty(widget.DomainEvents);
        Assert.Single(await services.WidgetsAsync(c => c.Set<OutboxMessage>().ToListAsync()));
    }

    [Fact]
    public async Task Domain_events_without_a_mapping_write_nothing()
    {
        await using var services = InMemoryTestModules.Create();
        await services.SaveWidgetAsync(Guid.NewGuid(), Now);
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<WidgetsDbContext>();
        var widget = await context.Widgets.SingleAsync(TestContext.Current.CancellationToken);

        widget.Polish(Now);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.Empty(widget.DomainEvents);
        Assert.Single(await services.WidgetsAsync(c => c.Set<OutboxMessage>().ToListAsync()));
    }
}
