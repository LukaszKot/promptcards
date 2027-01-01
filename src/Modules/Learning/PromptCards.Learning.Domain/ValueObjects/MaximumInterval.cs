using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record MaximumInterval
{
    public const int MaxDays = 36500;

    public static readonly MaximumInterval Default = new(MaxDays);

    public static readonly Error OutOfRangeError = new("preset.maximum-interval-out-of-range", "The maximum interval must be between 1 and 36,500 days.");

    private MaximumInterval(int value) => Value = value;

    public int Value { get; }

    public static Result<MaximumInterval> Create(int value) => value is >= 1 and <= MaxDays ? new MaximumInterval(value) : OutOfRangeError;
}
