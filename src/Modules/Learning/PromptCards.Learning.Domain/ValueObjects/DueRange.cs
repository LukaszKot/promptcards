using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record DueRange
{
    public static readonly Error InvalidError = new(
        "prompt.invalid-due", $"A due date must be a number of days such as 3, or a range such as 1-7, up to {MaximumInterval.MaxDays} days.");

    private DueRange(int first, int last) => (First, Last) = (first, last);

    public int First { get; }

    public int Last { get; }

    public static Result<DueRange> Create(string? value) => throw new NotImplementedException();

    public int Pick(Random random) => throw new NotImplementedException();
}
