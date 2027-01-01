using PromptCards.SharedKernel.Results;

namespace PromptCards.Identity.Domain.ValueObjects;

public sealed record DisplayName
{
    public const int MaxLength = 256;

    public static readonly Error EmptyError = new("user.empty-display-name", "A display name can't be empty.");

    public static readonly Error TooLongError = new("user.display-name-too-long", $"A display name can't be longer than {MaxLength} characters.");

    private DisplayName(string value) => Value = value;

    public string Value { get; }

    public static Result<DisplayName> Create(string? value) =>
        string.IsNullOrWhiteSpace(value) ? EmptyError
        : value.Length > MaxLength ? TooLongError
        : new DisplayName(value);

    public override string ToString() => Value;
}
