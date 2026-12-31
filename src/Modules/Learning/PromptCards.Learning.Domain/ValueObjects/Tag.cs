using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record Tag
{
    public const int MaxLength = 200;

    public static readonly Error Empty = new("tag.empty-name", "A tag can't be empty.");

    public static readonly Error TooLong = new("tag.name-too-long", $"A tag can't be longer than {MaxLength} characters.");

    private Tag(string value) => Value = value;

    public string Value { get; }

    public static Result<Tag> Create(string? value) =>
        string.IsNullOrWhiteSpace(value) ? Empty
        : value.Trim().Length > MaxLength ? TooLong
        : new Tag(value.Trim());

    public bool Equals(Tag? other) => other is not null && string.Equals(Value, other.Value, StringComparison.OrdinalIgnoreCase);

    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Value);

    public override string ToString() => Value;
}
