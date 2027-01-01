using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record ReviewCount
{
    public static readonly Error NegativeError = new("prompt.negative-reps", "A review count can't be negative.");

    private ReviewCount(int value) => Value = value;

    public int Value { get; private init; }

    public static Result<ReviewCount> Create(int value) => value >= 0 ? new ReviewCount(value) : NegativeError;
}
