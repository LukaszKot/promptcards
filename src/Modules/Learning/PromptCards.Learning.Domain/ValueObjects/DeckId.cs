using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record DeckId
{
    public static readonly Error EmptyError = new("deck.empty-id", "A deck ID can't be empty.");

    private DeckId(Guid value) => Value = value;

    public Guid Value { get; }

    public static DeckId New() => new(Guid.CreateVersion7());

    public static Result<DeckId> Create(Guid value) => value == Guid.Empty ? EmptyError : new DeckId(value);

    public override string ToString() => Value.ToString();
}
