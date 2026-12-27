using Azure.Messaging.ServiceBus;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

using PromptCards.IntegrationTests.Messaging;

namespace PromptCards.Api.Tests;

public class ServiceBusConsumerTests(ServiceBusFixture serviceBus) : IClassFixture<ServiceBusFixture>
{
    private const string Queue = "api";

    [Fact]
    public async Task The_API_consumes_its_queue_when_Service_Bus_is_configured()
    {
        await using var client = new ServiceBusClient(serviceBus.ConnectionString);
        await using var sender = client.CreateSender(Queue);
        await sender.SendMessageAsync(
            new ServiceBusMessage("{}") { MessageId = Guid.NewGuid().ToString(), Subject = "test.probe" },
            TestContext.Current.CancellationToken);

        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseSetting("ServiceBus:ConnectionString", serviceBus.ConnectionString)
            .UseSetting("ServiceBus:QueueName", Queue));
        using var api = factory.CreateClient();

        await using var receiver = client.CreateReceiver(Queue);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        while (await receiver.PeekMessageAsync(fromSequenceNumber: 0, timeout.Token) is not { DeliveryCount: > 0 })
        {
            await Task.Delay(TimeSpan.FromMilliseconds(250), timeout.Token);
        }
    }
}
