namespace PromptCards.IntegrationTests.Messaging;

[CollectionDefinition(Name)]
public sealed class MessagingCollection : ICollectionFixture<SqlServerFixture>, ICollectionFixture<ServiceBusFixture>
{
    public const string Name = "Messaging";
}
