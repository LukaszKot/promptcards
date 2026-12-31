using PromptCards.Learning.Domain.Entities;
using PromptCards.Learning.Domain.Events;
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
        FirstFieldHash firstFieldHash,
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

    public FirstFieldHash FirstFieldHash { get; private set; }

    public IReadOnlyList<CardTag> Tags => _tags;

    public CardSource Source { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static Card Create(
        UserId userId,
        DeckId deckId,
        CardContent content,
        IEnumerable<Tag> tags,
        CardSource source,
        DateTimeOffset now)
    {
        var card = new Card(CardId.New(), userId, deckId, content.Type, content.Fields.HashFirstField(content.Type), source, now, now)
        {
            Fields = content.Fields,
        };
        card._tags.AddRange(tags.Distinct().Select(tag => new CardTag(card.Id, userId, tag)));
        card.Raise(new CardCreated(card.Id, userId, card.TakeSnapshot(), now));

        return card;
    }

    public void Edit(CardContent content, DeckId deckId, IEnumerable<Tag> tags, DateTimeOffset now)
    {
        var before = TakeSnapshot();
        if (ChangeContent(content) | MoveTo(deckId) | ReplaceTags(tags))
        {
            UpdatedAt = now;
            Raise(new CardUpdated(Id, UserId, before, TakeSnapshot(), now));
        }
    }

    public void Delete(DateTimeOffset now)
    {
        DeletedAt = now;
        Raise(new CardDeleted(Id, UserId, TakeSnapshot(), now));
    }

    private CardSnapshot TakeSnapshot() => new(DeckId, Type, Fields, [.. _tags.Select(tag => tag.Tag)]);

    private bool ChangeContent(CardContent content)
    {
        if (content.Type == Type && content.Fields == Fields)
        {
            return false;
        }

        Type = content.Type;
        Fields = content.Fields;
        FirstFieldHash = content.Fields.HashFirstField(content.Type);

        return true;
    }

    private bool MoveTo(DeckId deckId)
    {
        var moved = deckId != DeckId;
        DeckId = deckId;

        return moved;
    }

    private bool ReplaceTags(IEnumerable<Tag> tags)
    {
        var wanted = tags.ToHashSet();
        var removed = _tags.RemoveAll(tag => !wanted.Contains(tag.Tag));
        var added = wanted.Except(_tags.Select(tag => tag.Tag)).Select(tag => new CardTag(Id, UserId, tag)).ToList();
        _tags.AddRange(added);

        return removed + added.Count > 0;
    }
}
