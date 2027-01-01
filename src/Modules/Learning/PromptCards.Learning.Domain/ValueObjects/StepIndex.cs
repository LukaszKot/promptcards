using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record StepIndex
{
    public static readonly Error NegativeError = new("prompt.negative-step", "A step can't be negative.");

    private StepIndex(int value) => Value = value;

    public int Value { get; private init; }

    public static Result<StepIndex> Create(int value) => value >= 0 ? new StepIndex(value) : NegativeError;
}
