using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record DeviceId
{
    public const int MaxLength = 100;

    public static readonly Error EmptyError = new("device.empty-id", "A device ID can't be empty.");

    public static readonly Error TooLongError = new("device.id-too-long", $"A device ID can't be longer than {MaxLength} characters.");

    private DeviceId(string value) => Value = value;

    public string Value { get; }

    public static Result<DeviceId> Create(string? value) =>
        string.IsNullOrWhiteSpace(value) ? EmptyError
        : value.Length > MaxLength ? TooLongError
        : new DeviceId(value);

    public override string ToString() => Value;
}
