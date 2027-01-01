using System.Buffers.Binary;
using System.Security.Cryptography;

namespace PromptCards.Scheduling;

public static class DeterministicFuzz
{
    public const int LongestBalancedInterval = 96;

    private const double MinFuzzedInterval = 2.5;
    private const int MaxBalancedInterval = 90;

    public static IntervalFuzz ForPrompt(Guid promptId, int reps, DueLoad load) =>
        WithFraction(Fraction(promptId, reps), load);

    public static IntervalFuzz WithFraction(double fraction, DueLoad load) => (interval, minimum, maximum) =>
    {
        var (lowest, highest) = Range(interval, minimum, maximum);
        return interval <= MaxBalancedInterval
            ? Balance(lowest, highest, fraction, load)
            : (int)(lowest + (fraction * (1 + highest - lowest)));
    };

    public static double Fraction(Guid promptId, int reps)
    {
        Span<byte> seed = stackalloc byte[20];
        promptId.TryWriteBytes(seed, bigEndian: true, out _);
        BinaryPrimitives.WriteInt32BigEndian(seed[16..], reps);

        Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(seed, hash);

        return (BinaryPrimitives.ReadUInt64BigEndian(hash) >> 11) / (double)(1L << 53);
    }

    private static (int Lowest, int Highest) Range(int interval, int minimum, int maximum)
    {
        var delta = interval < MinFuzzedInterval
            ? 0
            : 1 + (0.15 * Span(MinFuzzedInterval, 7)) + (0.10 * Span(7, 20)) + (0.05 * Span(20, double.MaxValue));
        var lowest = Bound(interval - delta);
        var highest = Bound(interval + delta);

        return lowest == highest && highest > 2 && highest < maximum
            ? (lowest, highest + 1)
            : (lowest, highest);

        double Span(double start, double end) => Math.Max(Math.Min(interval, end) - start, 0);

        int Bound(double days) =>
            (int)Math.Clamp(Math.Round(days, MidpointRounding.AwayFromZero), minimum, maximum);
    }

    private static int Balance(int lowest, int highest, double fraction, DueLoad load)
    {
        var weights = Enumerable.Range(lowest, highest - lowest + 1).Select(day => Weight(day, load)).ToArray();
        var target = fraction * weights.Sum();
        var total = 0.0;

        for (var index = 0; index < weights.Length; index++)
        {
            total += weights[index];
            if (target < total)
            {
                return lowest + index;
            }
        }

        return highest;
    }

    private static double Weight(int day, DueLoad load)
    {
        var dueCount = day < load.DueCounts.Count ? load.DueCounts[day] : 0;
        return dueCount == 0
            ? 1
            : Math.Pow(dueCount, -2.15) * Math.Pow(day, -3) * SiblingModifier(day, load.SiblingDays);
    }

    private static double SiblingModifier(int day, IEnumerable<int> siblingDays) =>
        siblingDays.Aggregate(1.0, (modifier, siblingDay) => modifier * (Math.Abs(day - siblingDay) switch
        {
            0 => 1e-6,
            var distance => Math.Min(distance * 0.2, 1),
        }));
}
