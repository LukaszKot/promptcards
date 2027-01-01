using PromptCards.Scheduling;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record FsrsParameters
{
    public static readonly FsrsParameters Default = new(Fsrs6.DefaultParameters);

    public static readonly Error InvalidError = new("preset.invalid-fsrs-parameters", "FSRS-6 needs exactly 21 numbers.");

    private FsrsParameters(IEnumerable<double> values) => Values = Array.AsReadOnly(values.ToArray());

    public IReadOnlyList<double> Values { get; }

    public static Result<FsrsParameters> Create(IReadOnlyList<double> values) =>
        values.Count == Fsrs6.DefaultParameters.Count && values.All(double.IsFinite) ? new FsrsParameters(values) : InvalidError;

    public bool Equals(FsrsParameters? other) => other is not null && Values.SequenceEqual(other.Values);

    public override int GetHashCode() => Values.Aggregate(0, HashCode.Combine);
}
