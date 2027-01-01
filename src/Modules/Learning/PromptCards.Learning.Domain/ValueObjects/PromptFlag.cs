using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record PromptFlag
{
    public static readonly PromptFlag None = new(0);

    public static readonly Error OutOfRangeError = new("prompt.flag-out-of-range", "A flag must be between 0 and 7.");

    private PromptFlag(int value) => Value = value;

    public int Value { get; }

    public static Result<PromptFlag> Create(int value) => value is >= 0 and <= 7 ? new PromptFlag(value) : OutOfRangeError;
}
