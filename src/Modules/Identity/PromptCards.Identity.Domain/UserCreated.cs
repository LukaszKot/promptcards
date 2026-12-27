using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Identity.Domain;

public sealed record UserCreated(UserId UserId, DateTimeOffset OccurredAt) : IDomainEvent;
