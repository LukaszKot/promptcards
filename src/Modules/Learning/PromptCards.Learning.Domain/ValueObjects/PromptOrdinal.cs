using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record PromptOrdinal
{
    public static readonly Error OutOfRangeError = new("prompt.ordinal-out-of-range", "A prompt's ordinal must be between 1 and 50.");

    private PromptOrdinal(int value) => Value = value;

    public int Value { get; }

    public static Result<PromptOrdinal> Create(int value) => value is >= 1 and <= 50 ? new PromptOrdinal(value) : OutOfRangeError;
}
