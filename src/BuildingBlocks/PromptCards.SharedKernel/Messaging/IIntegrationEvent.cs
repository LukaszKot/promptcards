namespace PromptCards.SharedKernel.Messaging;

public interface IIntegrationEvent
{
    Guid? UserId { get; }
}
