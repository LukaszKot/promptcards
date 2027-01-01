using System.Globalization;

namespace PromptCards.Scheduling;

public static class IntervalLabel
{
    private const double DaysPerYear = 365;
    private const double DaysPerMonth = DaysPerYear / 12;

    public static string Of(TimeSpan interval) => interval switch
    {
        { TotalMinutes: < 1 } => Whole(interval.TotalSeconds, "s"),
        { TotalHours: < 1 } => Whole(interval.TotalMinutes, "m"),
        { TotalDays: < 1 } => OneDecimal(interval.TotalHours, "h"),
        { TotalDays: < DaysPerMonth } => Whole(interval.TotalDays, "d"),
        { TotalDays: < DaysPerYear } => OneDecimal(interval.TotalDays / DaysPerMonth, "mo"),
        _ => OneDecimal(interval.TotalDays / DaysPerYear, "y"),
    };

    private static string Whole(double value, string unit) => Format(value, "0", unit);

    private static string OneDecimal(double value, string unit) => Format(value, "0.#", unit);

    private static string Format(double value, string format, string unit) =>
        value.ToString(format, CultureInfo.InvariantCulture) + unit;
}
