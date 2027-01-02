namespace PromptCards.Scheduling;

public static class Fsrs6
{
    public const double MinStability = 0.001;
    public const double MaxStability = 36500;
    public const double MinDifficulty = 1;
    public const double MaxDifficulty = 10;

    private static readonly double[] W =
    [
        0.212, 1.2931, 2.3065, 8.2956, 6.4133, 0.8334, 3.0194, 0.001, 1.8722, 0.1666,
        0.796, 1.4835, 0.0614, 0.2629, 1.6483, 0.6014, 1.8729, 0.5425, 0.0912, 0.0658, 0.1542,
    ];

    public static IReadOnlyList<double> DefaultParameters { get; } = Array.AsReadOnly(W);

    public static double Decay => W[20];

    public static double Factor { get; } = Math.Pow(0.9, -1 / W[20]) - 1;

    public static double Retrievability(int elapsedDays, double stability) =>
        Math.Pow(1 + (Factor * elapsedDays / stability), -W[20]);

    public static double Interval(double desiredRetention, double stability) =>
        stability / Factor * (Math.Pow(desiredRetention, -1 / W[20]) - 1);

    public static MemoryState InitialState(Rating rating) =>
        new(W[(int)rating - 1], ClampDifficulty(InitialDifficulty(rating)));

    public static MemoryState NextState(MemoryState state, int elapsedDays, Rating rating)
    {
        var stability = elapsedDays == 0 ? ShortTermStability(state, rating)
            : rating == Rating.Again ? LapseStability(state, elapsedDays)
            : RecallStability(state, elapsedDays, rating);

        return new(Math.Clamp(stability, MinStability, MaxStability), NextDifficulty(state.Difficulty, rating));
    }

    public static int ScheduledDays(double stability, double desiredRetention, int maximumInterval)
    {
        var days = Math.Round(Interval(desiredRetention, stability), MidpointRounding.AwayFromZero);
        return (int)Math.Clamp(days, 1, maximumInterval);
    }

    public static ReviewIntervals ReviewIntervals(
        MemoryState state, int elapsedDays, double desiredRetention, int maximumInterval)
    {
        var good = DaysAfter(Rating.Good);
        var hard = Math.Min(DaysAfter(Rating.Hard), good);
        good = Math.Max(good, hard + 1);
        var easy = Math.Max(DaysAfter(Rating.Easy), good + 1);

        return new(hard, Math.Min(good, maximumInterval), Math.Min(easy, maximumInterval));

        int DaysAfter(Rating rating) =>
            ScheduledDays(NextState(state, elapsedDays, rating).Stability, desiredRetention, maximumInterval);
    }

    private static double InitialDifficulty(Rating rating) => W[4] - Math.Exp(W[5] * ((int)rating - 1)) + 1;

    private static double NextDifficulty(double difficulty, Rating rating)
    {
        var damped = difficulty - (W[6] * ((int)rating - 3) * (10 - difficulty) / 9);
        return ClampDifficulty((W[7] * InitialDifficulty(Rating.Easy)) + ((1 - W[7]) * damped));
    }

    private static double ClampDifficulty(double difficulty) => Math.Clamp(difficulty, MinDifficulty, MaxDifficulty);

    private static double RecallStability(MemoryState state, int elapsedDays, Rating rating)
    {
        var (stability, difficulty) = state;
        var multiplier = rating switch
        {
            Rating.Hard => W[15],
            Rating.Easy => W[16],
            _ => 1,
        };
        var growth = Math.Exp(W[8])
            * (11 - difficulty)
            * Math.Pow(stability, -W[9])
            * (Math.Exp(W[10] * (1 - Retrievability(elapsedDays, stability))) - 1)
            * multiplier;

        return stability * (1 + growth);
    }

    private static double LapseStability(MemoryState state, int elapsedDays)
    {
        var (stability, difficulty) = state;
        var forgotten = W[11]
            * Math.Pow(difficulty, -W[12])
            * (Math.Pow(stability + 1, W[13]) - 1)
            * Math.Exp(W[14] * (1 - Retrievability(elapsedDays, stability)));

        return Math.Min(stability / Math.Exp(W[17] * W[18]), forgotten);
    }

    private static double ShortTermStability(MemoryState state, Rating rating)
    {
        var increase = Math.Exp(W[17] * ((int)rating - 3 + W[18])) * Math.Pow(state.Stability, -W[19]);
        return state.Stability * (rating == Rating.Again ? increase : Math.Max(increase, 1));
    }
}
