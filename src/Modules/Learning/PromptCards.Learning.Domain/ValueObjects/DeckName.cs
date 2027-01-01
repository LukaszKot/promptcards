using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record DeckName
{
    public const int MaxLength = 200;

    public const string Separator = "::";

    public static readonly DeckName Default = new("Default");

    public static readonly Error EmptyError = new("deck.empty-name", "A deck name can't be empty.");

    public static readonly Error TooLongError = new("deck.name-too-long", $"A deck name can't be longer than {MaxLength} characters.");

    public static readonly Error SeparatorError = new("deck.name-has-separator", "A deck name can't contain ::.");

    private DeckName(string value) => Value = value;

    public string Value { get; }

    public static Result<DeckName> Create(string? value) =>
        string.IsNullOrWhiteSpace(value) ? EmptyError
        : value.Trim().Length > MaxLength ? TooLongError
        : value.Contains(Separator, StringComparison.Ordinal) ? SeparatorError
        : new DeckName(value.Trim());

    public override string ToString() => Value;
}
