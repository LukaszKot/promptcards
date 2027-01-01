using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record RelearningSteps
{
    public static readonly RelearningSteps Default = new([TimeSpan.FromMinutes(10)]);

    public static readonly Error NotPositiveError = new("preset.relearning-step-not-positive", "A relearning step must be longer than zero.");

    private RelearningSteps(IEnumerable<TimeSpan> values) => Values = Array.AsReadOnly(values.ToArray());

    public IReadOnlyList<TimeSpan> Values { get; }

    public static Result<RelearningSteps> Create(IReadOnlyList<TimeSpan> values) =>
        values.Any(step => step <= TimeSpan.Zero) ? NotPositiveError
        : values.Any(step => step > StepList.MaxStep) ? StepList.TooLongError
        : new RelearningSteps(values);

    public static Result<RelearningSteps> Parse(string? text) => StepList.Parse(text).OnSuccess(Create);

    public bool Equals(RelearningSteps? other) => other is not null && Values.SequenceEqual(other.Values);

    public override int GetHashCode() => Values.Aggregate(0, HashCode.Combine);

    public override string ToString() => StepList.Format(Values);
}
