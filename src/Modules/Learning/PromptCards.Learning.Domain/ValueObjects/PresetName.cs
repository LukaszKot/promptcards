using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record PresetName
{
    public const int MaxLength = 200;

    public static readonly PresetName Default = new("Default");

    public static readonly Error EmptyError = new("preset.empty-name", "A preset name can't be empty.");

    public static readonly Error TooLongError = new("preset.name-too-long", $"A preset name can't be longer than {MaxLength} characters.");

    private PresetName(string value) => Value = value;

    public string Value { get; }

    public static Result<PresetName> Create(string? value) =>
        string.IsNullOrWhiteSpace(value) ? EmptyError
        : value.Length > MaxLength ? TooLongError
        : new PresetName(value);

    public override string ToString() => Value;
}
