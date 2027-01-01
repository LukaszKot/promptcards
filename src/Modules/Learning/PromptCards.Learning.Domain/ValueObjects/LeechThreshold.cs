using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record LeechThreshold
{
    public static readonly LeechThreshold Default = new(8);

    public static readonly Error NegativeError = new("preset.negative-leech-threshold", "The leech threshold can't be negative.");

    private LeechThreshold(int value) => Value = value;

    public int Value { get; }

    public static Result<LeechThreshold> Create(int value) => value >= 0 ? new LeechThreshold(value) : NegativeError;
}
