using Azure.Messaging.ServiceBus;

using PromptCards.Messaging.UnitTests.TestModules;

namespace PromptCards.IntegrationTests.Messaging;

[Collection(ApiCollection.Name)]
public class ApiServiceBusConsumerTests(ApiFixture fixture)
{
    [Fact]
    public async Task The_API_consumes_its_queue()
    {
        await using var client = new ServiceBusClient(fixture.ServiceBusConnectionString);
        await using var sender = client.CreateSender(ApiFixture.QueueName);
        var messageId = Guid.NewGuid().ToString();

        await sender.SendMessageAsync(
            new ServiceBusMessage("{}") { MessageId = messageId, Subject = "test.probe" },
            TestContext.Current.CancellationToken);

        await TestModuleServices.EventuallyAsync(async () =>
            (await fixture.ApiLogsAsync()).Contains(messageId, StringComparison.Ordinal));
    }
}
