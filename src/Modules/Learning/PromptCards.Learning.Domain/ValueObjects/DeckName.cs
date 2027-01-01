using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record DeckName
{
    public const int MaxLength = 200;

    public static readonly DeckName Default = new("Default");

    public static readonly Error EmptyError = new("deck.empty-name", "A deck name can't be empty.");

    public static readonly Error TooLongError = new("deck.name-too-long", $"A deck name can't be longer than {MaxLength} characters.");

    private DeckName(string value) => Value = value;

    public string Value { get; }

    public static Result<DeckName> Create(string? value) =>
        string.IsNullOrWhiteSpace(value) ? EmptyError
        : value.Length > MaxLength ? TooLongError
        : new DeckName(value);

    public override string ToString() => Value;
}
