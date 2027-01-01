using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Domain.Events;

public sealed record CardDeleted(CardId CardId, UserId UserId, CardSnapshot Card, DateTimeOffset OccurredAt) : IDomainEvent;
