using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record DailyLimit
{
    public static readonly Error NegativeError = new("preset.negative-daily-limit", "A daily limit can't be negative.");

    private DailyLimit(int value) => Value = value;

    public int Value { get; }

    public static Result<DailyLimit> Create(int value) => value >= 0 ? new DailyLimit(value) : NegativeError;
}
