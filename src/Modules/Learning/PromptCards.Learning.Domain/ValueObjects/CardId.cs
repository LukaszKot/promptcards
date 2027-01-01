using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record CardId
{
    public static readonly Error EmptyError = new("card.empty-id", "A card ID can't be empty.");

    private CardId(Guid value) => Value = value;

    public Guid Value { get; }

    public static CardId New() => new(Guid.CreateVersion7());

    public static Result<CardId> Create(Guid value) => value == Guid.Empty ? EmptyError : new CardId(value);

    public override string ToString() => Value.ToString();
}
