using PromptCards.SharedKernel.Results;

namespace PromptCards.Identity.Domain.ValueObjects;

public sealed record DisplayName
{
    public const int MaxLength = 256;

    public static readonly Error Empty = new("user.empty-display-name", "A display name can't be empty.");

    public static readonly Error TooLong = new("user.display-name-too-long", $"A display name can't be longer than {MaxLength} characters.");

    private DisplayName(string value) => Value = value;

    public string Value { get; }

    public static Result<DisplayName> Create(string? value) =>
        string.IsNullOrWhiteSpace(value) ? Empty
        : value.Length > MaxLength ? TooLong
        : new DisplayName(value);

    public override string ToString() => Value;
}
