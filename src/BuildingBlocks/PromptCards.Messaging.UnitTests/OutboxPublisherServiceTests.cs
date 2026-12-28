using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using PromptCards.Messaging.Outbox;
using PromptCards.Messaging.UnitTests.TestModules;

namespace PromptCards.Messaging.UnitTests;

public class OutboxPublisherServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 9, 0, 0, TimeSpan.Zero);

    private readonly FakeMessageSender _sender = new();
    private readonly RecordingTimeProvider _time = new(Now);
    private readonly InMemoryDatabaseRoot _database = new();

    [Fact]
    public async Task Sends_messages_left_from_before_the_start()
    {
        await SaveElsewhereAsync();
        await using var services = CreateServices();

        await services.RunHostedServicesAsync(() => SentAsync(services, 1));
    }

    [Fact]
    public async Task Sends_a_message_right_after_it_is_saved()
    {
        await using var services = CreateServices();

        await services.RunHostedServicesAsync(async () =>
        {
            await services.SaveWidgetAsync(Guid.NewGuid(), Now);
            await SentAsync(services, 1);
        });
    }

    [Fact]
    public async Task Does_not_look_for_messages_while_idle()
    {
        await using var services = CreateServices();

        await services.RunHostedServicesAsync(async () =>
        {
            await WaitingForAsync(Timeout.InfiniteTimeSpan);
            await SaveElsewhereAsync();

            _time.Advance(TimeSpan.FromHours(1));
            await Task.Delay(TimeSpan.FromMilliseconds(500), TestContext.Current.CancellationToken);
            Assert.Equal(0, await CountSentAsync(services));

            await services.SaveWidgetAsync(Guid.NewGuid(), Now);
            await SentAsync(services, 2);
        });
    }

    [Fact]
    public async Task Retries_a_failed_send_after_30_seconds_and_then_goes_idle()
    {
        await SaveElsewhereAsync();
        _sender.Fail = true;
        await using var services = CreateServices();

        await services.RunHostedServicesAsync(async () =>
        {
            await WaitingForAsync(TimeSpan.FromSeconds(30));
            _sender.Fail = false;

            _time.Advance(TimeSpan.FromSeconds(30));

            await SentAsync(services, 1);
            await WaitingForAsync(Timeout.InfiniteTimeSpan);
        });
    }

    private Task WaitingForAsync(TimeSpan wait) =>
        TestModuleServices.EventuallyAsync(() => Task.FromResult(_time.LastWait == wait));

    private ServiceProvider CreateServices() =>
        InMemoryTestModules.Create(
            services => services.AddSingleton<TimeProvider>(_time).AddSingleton<IMessageSender>(_sender),
            _database);

    private async Task SaveElsewhereAsync()
    {
        await using var services = InMemoryTestModules.Create(database: _database);
        await services.SaveWidgetAsync(Guid.NewGuid(), Now);
    }

    private static Task SentAsync(IServiceProvider services, int count) =>
        TestModuleServices.EventuallyAsync(async () => await CountSentAsync(services) == count);

    private static Task<int> CountSentAsync(IServiceProvider services) =>
        services.WidgetsAsync(context => context.Set<OutboxMessage>().CountAsync(message => message.SentAt != null));
}
