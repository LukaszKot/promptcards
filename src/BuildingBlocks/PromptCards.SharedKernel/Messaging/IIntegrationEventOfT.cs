namespace PromptCards.SharedKernel.Messaging;

public interface IIntegrationEvent<TSelf> : IIntegrationEvent
    where TSelf : IIntegrationEvent<TSelf>
{
    static abstract string EventType { get; }
}
