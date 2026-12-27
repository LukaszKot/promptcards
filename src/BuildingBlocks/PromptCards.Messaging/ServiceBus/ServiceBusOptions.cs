using Azure.Identity;
using Azure.Messaging.ServiceBus;

namespace PromptCards.Messaging.ServiceBus;

public sealed class ServiceBusOptions
{
    public const string Section = "ServiceBus";

    public string? FullyQualifiedNamespace { get; set; }

    public string? QueueName { get; set; }

    public string? ClientId { get; set; }

    public string? ConnectionString { get; set; }

    internal bool IsConfigured =>
        !string.IsNullOrEmpty(QueueName)
        && (!string.IsNullOrEmpty(ConnectionString) || !string.IsNullOrEmpty(FullyQualifiedNamespace));

    internal ServiceBusClient CreateClient()
    {
        if (!string.IsNullOrEmpty(ConnectionString))
        {
            return new ServiceBusClient(ConnectionString);
        }

        if (string.IsNullOrEmpty(ClientId))
        {
            throw new InvalidOperationException("ServiceBus:ClientId is required with ServiceBus:FullyQualifiedNamespace.");
        }

        return new ServiceBusClient(
            FullyQualifiedNamespace,
            new ManagedIdentityCredential(ManagedIdentityId.FromUserAssignedClientId(ClientId)));
    }
}
