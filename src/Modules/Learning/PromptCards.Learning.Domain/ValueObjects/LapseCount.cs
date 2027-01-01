using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record LapseCount
{
    public static readonly Error NegativeError = new("prompt.negative-lapses", "A lapse count can't be negative.");

    private LapseCount(int value) => Value = value;

    public int Value { get; private init; }

    public static Result<LapseCount> Create(int value) => value >= 0 ? new LapseCount(value) : NegativeError;
}
