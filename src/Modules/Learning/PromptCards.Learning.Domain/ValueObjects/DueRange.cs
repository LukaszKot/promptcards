using System.Globalization;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record DueRange
{
    public static readonly Error InvalidError = new(
        "prompt.invalid-due", $"A due date must be a number of days such as 3, or a range such as 1-7, up to {MaximumInterval.MaxDays} days.");

    private DueRange(int first, int last) => (First, Last) = (first, last);

    public int First { get; }

    public int Last { get; }

    public static Result<DueRange> Create(string? value)
    {
        var days = (value ?? string.Empty).Split('-').Select(Parse).ToList();

        return days is [{ } first, ..] and [.., { } last] && days.Count <= 2 && first <= last ? new DueRange(first, last) : InvalidError;
    }

    public int Pick(Random random) => random.Next(First, Last + 1);

    private static int? Parse(string value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var days) && days <= MaximumInterval.MaxDays ? days : null;
}
