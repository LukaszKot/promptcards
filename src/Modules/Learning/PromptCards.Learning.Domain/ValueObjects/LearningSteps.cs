using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record LearningSteps
{
    public static readonly LearningSteps Default = new([TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(10)]);

    public static readonly Error EmptyError = new("preset.no-learning-steps", "At least one learning step is required.");

    public static readonly Error NotPositiveError = new("preset.learning-step-not-positive", "A learning step must be longer than zero.");

    private LearningSteps(IEnumerable<TimeSpan> values) => Values = Array.AsReadOnly(values.ToArray());

    public IReadOnlyList<TimeSpan> Values { get; }

    public static Result<LearningSteps> Create(IReadOnlyList<TimeSpan> values) =>
        values.Count == 0 ? EmptyError
        : values.Any(step => step <= TimeSpan.Zero) ? NotPositiveError
        : values.Any(step => step > StepList.MaxStep) ? StepList.TooLongError
        : new LearningSteps(values);

    public static Result<LearningSteps> Parse(string? text) => StepList.Parse(text).OnSuccess(Create);

    public bool Equals(LearningSteps? other) => other is not null && Values.SequenceEqual(other.Values);

    public override int GetHashCode() => Values.Aggregate(0, HashCode.Combine);

    public override string ToString() => StepList.Format(Values);
}
