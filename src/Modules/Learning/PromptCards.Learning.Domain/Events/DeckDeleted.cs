using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Domain.Events;

public sealed record DeckDeleted(DeckId DeckId, UserId UserId, DeckSnapshot Deck, int Cards, DateTimeOffset OccurredAt) : IDomainEvent;
