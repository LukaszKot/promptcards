using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record DesiredRetention
{
    public static readonly DesiredRetention Default = new(0.9);

    public static readonly Error OutOfRangeError = new("preset.desired-retention-out-of-range", "The desired retention must be between 0.70 and 0.97.");

    private DesiredRetention(double value) => Value = value;

    public double Value { get; }

    public static Result<DesiredRetention> Create(double value) => value is >= 0.7 and <= 0.97 ? new DesiredRetention(value) : OutOfRangeError;
}
