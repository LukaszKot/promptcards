using System.Globalization;
using System.Text.RegularExpressions;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public static partial class StepList
{
    public static readonly TimeSpan MaxStep = TimeSpan.FromDays(MaximumInterval.MaxDays);

    public static readonly Error InvalidError = new(
        "preset.invalid-steps", "Steps must be whole numbers with a unit (s, m, h or d), separated by spaces, such as 1m 10m 1d.");

    public static readonly Error TooLongError = new("preset.step-too-long", "A step can't be longer than 36,500 days.");

    private static readonly (string Symbol, long Seconds)[] Units = [("d", 86_400), ("h", 3_600), ("m", 60), ("s", 1)];

    public static Result<IReadOnlyList<TimeSpan>> Parse(string? text)
    {
        var steps = (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(ParseStep).ToArray();

        return Result.Combine(steps).OnSuccess(IReadOnlyList<TimeSpan> () => [.. steps.Select(step => step.Value)]);
    }

    public static string Format(IEnumerable<TimeSpan> steps) => string.Join(' ', steps.Select(FormatStep));

    private static Result<TimeSpan> ParseStep(string text)
    {
        var match = Step().Match(text);
        if (!match.Success || !int.TryParse(match.Groups[1].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out var count))
        {
            return InvalidError;
        }

        var seconds = count * Units.Single(unit => unit.Symbol == match.Groups[2].Value).Seconds;

        return seconds <= MaxStep.TotalSeconds ? TimeSpan.FromSeconds(seconds) : TooLongError;
    }

    private static string FormatStep(TimeSpan step)
    {
        var seconds = (long)step.TotalSeconds;
        var unit = Units.First(unit => seconds % unit.Seconds == 0);

        return string.Create(CultureInfo.InvariantCulture, $"{seconds / unit.Seconds}{unit.Symbol}");
    }

    [GeneratedRegex(@"\A([0-9]+)([smhd])\z", RegexOptions.CultureInvariant)]
    private static partial Regex Step();
}
