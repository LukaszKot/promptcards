using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Domain.Events;

public sealed record DeckCreated(DeckId DeckId, UserId UserId, DeckSnapshot Deck, DateTimeOffset OccurredAt) : IDomainEvent;
