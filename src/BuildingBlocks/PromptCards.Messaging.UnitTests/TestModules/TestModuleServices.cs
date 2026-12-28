using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using PromptCards.SharedKernel.Messaging;

namespace PromptCards.Messaging.UnitTests.TestModules;

public static class TestModuleServices
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(90);

    public static ServiceProvider Create(
        Action<DbContextOptionsBuilder> useDatabase,
        Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        configure?.Invoke(services);
        services.AddOutbox<WidgetsDbContext, WidgetEventMapper>();
        services.AddDbContext<WidgetsDbContext>((provider, options) =>
        {
            useDatabase(options);
            options.UseOutbox<WidgetsDbContext>(provider);
        });
        services.AddDbContext<JournalDbContext>(useDatabase);

        return services.BuildServiceProvider();
    }

    public static IServiceCollection AddJournalHandler<THandler>(this IServiceCollection services)
        where THandler : class, IIntegrationEventHandler<WidgetCreatedEvent> =>
        services.AddIntegrationEventHandler<WidgetCreatedEvent, THandler, JournalDbContext>();

    public static async Task<Widget> SaveWidgetAsync(this IServiceProvider services, Guid ownerId, DateTimeOffset occurredAt)
    {
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<WidgetsDbContext>();
        var widget = Widget.Create(ownerId, occurredAt);
        context.Widgets.Add(widget);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        return widget;
    }

    public static Task<T> WidgetsAsync<T>(this IServiceProvider services, Func<WidgetsDbContext, Task<T>> query) =>
        QueryAsync(services, query);

    public static Task<T> JournalAsync<T>(this IServiceProvider services, Func<JournalDbContext, Task<T>> query) =>
        QueryAsync(services, query);

    public static async Task RunHostedServicesAsync(this IServiceProvider services, Func<Task> action)
    {
        var hostedServices = services.GetServices<IHostedService>().ToArray();
        foreach (var hostedService in hostedServices)
        {
            await hostedService.StartAsync(TestContext.Current.CancellationToken);
        }

        try
        {
            await action();
        }
        finally
        {
            foreach (var hostedService in hostedServices)
            {
                await hostedService.StopAsync(CancellationToken.None);
            }
        }
    }

    public static async Task EventuallyAsync(Func<Task<bool>> condition)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(Timeout);
        while (!await condition())
        {
            await Task.Delay(TimeSpan.FromMilliseconds(100), timeout.Token);
        }
    }

    private static async Task<T> QueryAsync<TContext, T>(IServiceProvider services, Func<TContext, Task<T>> query)
        where TContext : DbContext
    {
        await using var scope = services.CreateAsyncScope();

        return await query(scope.ServiceProvider.GetRequiredService<TContext>());
    }
}
