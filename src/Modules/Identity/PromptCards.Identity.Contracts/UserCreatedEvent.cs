using PromptCards.SharedKernel.Messaging;

namespace PromptCards.Identity.Contracts;

public sealed record UserCreatedEvent(Guid UserId, DateTimeOffset OccurredAt) : IIntegrationEvent<UserCreatedEvent>
{
    public static string EventType => "identity.user-created";

    Guid? IIntegrationEvent.UserId => UserId;
}
