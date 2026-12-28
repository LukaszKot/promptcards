using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Domain.Entities;

public sealed class CardTag
{
    internal CardTag(CardId cardId, UserId userId, Tag tag)
    {
        CardId = cardId;
        UserId = userId;
        Tag = tag;
    }

    public CardId CardId { get; private set; }

    public Card Card { get; private set; } = null!;

    public UserId UserId { get; private set; }

    public Tag Tag { get; private set; }
}
