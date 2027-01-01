using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record ScheduledDays
{
    public static readonly Error OutOfRangeError = new("prompt.scheduled-days-out-of-range", "An interval must be between 0 and 36,500 days.");

    private ScheduledDays(int value) => Value = value;

    public int Value { get; private init; }

    public static Result<ScheduledDays> Create(int value) => value is >= 0 and <= MaximumInterval.MaxDays ? new ScheduledDays(value) : OutOfRangeError;
}
