using System.Text.Json;

namespace PromptCards.Scheduling.UnitTests;

public class ConformanceTests
{
    private static readonly Dictionary<string, Sequence> Sequences = Load();

    public static TheoryData<string> Names => new(Sequences.Keys);

    [Fact]
    public void Suite_has_at_least_50_sequences() => Assert.True(Sequences.Count >= 50);

    [Theory]
    [MemberData(nameof(Names))]
    public void Matches_ts_fsrs(string name)
    {
        var sequence = Sequences[name];
        MemoryState? state = null;

        foreach (var (answer, index) in sequence.Answers.Select((answer, index) => (answer, index)))
        {
            var next = state is { } current
                ? Fsrs6.NextState(current, answer.ElapsedDays, answer.Rating)
                : Fsrs6.InitialState(answer.Rating);

            AssertClose(answer.Stability, next.Stability, $"answer {index}: stability");
            AssertClose(answer.Difficulty, next.Difficulty, $"answer {index}: difficulty");

            var interval = IntervalFor(sequence, state, next, answer);
            var expectedInterval = Math.Min(answer.Interval, sequence.MaximumInterval);
            Assert.True(expectedInterval == interval, $"answer {index}: interval expected {expectedInterval}, got {interval}");

            state = next;
        }
    }

    private static int IntervalFor(Sequence sequence, MemoryState? previous, MemoryState next, Answer answer)
    {
        if (previous is not { } state || answer.Rating == Rating.Again)
        {
            return Fsrs6.ScheduledDays(next.Stability, sequence.DesiredRetention, sequence.MaximumInterval);
        }

        var intervals = Fsrs6.ReviewIntervals(state, answer.ElapsedDays, sequence.DesiredRetention, sequence.MaximumInterval);
        return answer.Rating switch
        {
            Rating.Hard => intervals.Hard,
            Rating.Good => intervals.Good,
            _ => intervals.Easy,
        };
    }

    private static void AssertClose(double expected, double actual, string what)
    {
        var tolerance = Math.Max(1e-4, 1e-6 * Math.Abs(expected));
        Assert.True(Math.Abs(expected - actual) <= tolerance, $"{what} expected {expected}, got {actual}");
    }

    private static Dictionary<string, Sequence> Load()
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Vectors", "fsrs6.json"));
        return JsonSerializer.Deserialize<VectorFile>(json, JsonSerializerOptions.Web)!.Sequences
            .ToDictionary(sequence => sequence.Name);
    }

    private sealed record VectorFile(Sequence[] Sequences);

    private sealed record Sequence(string Name, double DesiredRetention, int MaximumInterval, Answer[] Answers);

    private sealed record Answer(int ElapsedDays, Rating Rating, double Stability, double Difficulty, int Interval);
}
