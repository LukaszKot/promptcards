using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Domain.Events;

public sealed record CardUpdated(CardId CardId, UserId UserId, CardSnapshot Before, CardSnapshot After, DateTimeOffset OccurredAt) : IDomainEvent;
