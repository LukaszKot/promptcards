using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Domain.Events;

public sealed record DeckUpdated(DeckId DeckId, UserId UserId, DeckSnapshot Before, DeckSnapshot After, DateTimeOffset OccurredAt) : IDomainEvent;
