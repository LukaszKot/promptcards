namespace PromptCards.Scheduling;

public sealed record StudyQueue(
    IReadOnlyList<QueueCandidate> Main,
    IReadOnlyList<QueueCandidate> IntradayLearning,
    QueueCounts Counts)
{
    public IEnumerable<QueueCandidate> All => Main.Concat(IntradayLearning);
}
