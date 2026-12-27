using Azure.Messaging.ServiceBus;

using Testcontainers.ServiceBus;

namespace PromptCards.IntegrationTests.Messaging;

public sealed class ServiceBusFixture : IAsyncLifetime
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(90);

    private readonly ServiceBusContainer _serviceBus =
        new ServiceBusBuilder("mcr.microsoft.com/azure-messaging/servicebus-emulator:2.0.1")
            .WithAcceptLicenseAgreement(true)
            .WithConfig(Path.Combine(AppContext.BaseDirectory, "servicebus-config.json"))
            .Build();

    public string ConnectionString => _serviceBus.GetConnectionString();

    public async Task QueueIsEmptyAsync(string queue)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(Timeout);
        await using var client = new ServiceBusClient(ConnectionString);
        while (true)
        {
            await using var receiver = client.CreateReceiver(queue);
            if (await receiver.PeekMessageAsync(cancellationToken: timeout.Token) is null)
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250), timeout.Token);
        }
    }

    public async ValueTask InitializeAsync() => await _serviceBus.StartAsync();

    public ValueTask DisposeAsync() => _serviceBus.DisposeAsync();
}
