using System.Text.Json;

using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;

using PromptCards.Identity.Application;
using PromptCards.Identity.Application.Commands;
using PromptCards.Identity.Contracts;
using PromptCards.Jobs;
using PromptCards.Messaging.Dispatch;
using PromptCards.SharedKernel.Users;

namespace PromptCards.IntegrationTests.Users;

public sealed class IsolationFixture : IAsyncLifetime
{
    private readonly SqlServerFixture _sqlServer = new();
    private ServiceProvider? _services;

    public UserId Ada { get; } = new(Guid.NewGuid());

    public UserId Grace { get; } = new(Guid.NewGuid());

    public async Task<T> AsUserAsync<T>(UserId? user, Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = _services!.CreateAsyncScope();
        if (user is not null)
        {
            scope.ServiceProvider.GetRequiredService<UserContext>().Set(user);
        }

        return await action(scope.ServiceProvider);
    }

    public Task<DispatchOutcome> DispatchUserCreatedAsync(UserId user, Guid messageId)
    {
        var payload = JsonSerializer.Serialize(new UserCreatedEvent(user.Value, DateTimeOffset.UtcNow), JsonSerializerOptions.Web);

        return _services!.GetRequiredService<IntegrationEventDispatcher>().DispatchAsync(
            new IncomingMessage(messageId.ToString(), UserCreatedEvent.EventType, user.Value.ToString(), payload),
            CancellationToken.None);
    }

    public string ConnectionStringFor(string database) =>
        new SqlConnectionStringBuilder(_sqlServer.ConnectionString) { InitialCatalog = database }.ConnectionString;

    public async Task ProvisionAsync(UserId user, string? displayName = null)
    {
        await AsUserAsync(user, async services =>
        {
            await ActivatorUtilities.CreateInstance<ProvisionUserHandler>(services)
                .Handle(new ProvisionUserCommand(displayName), CancellationToken.None);
            return await services.GetRequiredService<IIdentityDbContext>().SaveChangesAsync();
        });
        Assert.Equal(DispatchOutcome.Completed, await DispatchUserCreatedAsync(user, Guid.NewGuid()));
    }

    public async ValueTask InitializeAsync()
    {
        await _sqlServer.InitializeAsync();
        _services = ModuleServices.Create(ConnectionStringFor("isolation"));
        await DatabaseMigrator.MigrateAsync(_services);

        foreach (var user in new[] { Ada, Grace })
        {
            await ProvisionAsync(user);
            await AsUserAsync(user, services => TestRows.AddOneOfEachAsync(services, user));
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_services is not null)
        {
            await _services.DisposeAsync();
        }

        await _sqlServer.DisposeAsync();
    }
}
