using PromptCards.Learning.Domain.Entities;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Domain.Aggregates;

public sealed class Card : AggregateRoot<CardId>
{
    private readonly List<CardTag> _tags = [];

    private Card(
        CardId id,
        UserId userId,
        DeckId deckId,
        CardType type,
        byte[] firstFieldHash,
        CardSource source,
        DateTimeOffset createdAt,
        DateTimeOffset updatedAt)
        : base(id)
    {
        UserId = userId;
        DeckId = deckId;
        Type = type;
        FirstFieldHash = firstFieldHash;
        Source = source;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
    }

    public UserId UserId { get; private set; }

    public DeckId DeckId { get; private set; }

    public CardType Type { get; private set; }

    public CardFields Fields { get; private set; } = new();

    public byte[] FirstFieldHash { get; private set; }

    public IReadOnlyList<CardTag> Tags => _tags;

    public CardSource Source { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static Card Create(
        UserId userId,
        DeckId deckId,
        CardType type,
        CardFields fields,
        IEnumerable<string> tags,
        CardSource source,
        DateTimeOffset now)
    {
        var card = new Card(CardId.New(), userId, deckId, type, fields.HashFirstField(type), source, now, now) { Fields = fields };
        card._tags.AddRange(tags
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(tag => new CardTag(card.Id, userId, tag)));

        return card;
    }
}
