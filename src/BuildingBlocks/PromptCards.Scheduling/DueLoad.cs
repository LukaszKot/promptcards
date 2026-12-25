namespace PromptCards.Scheduling;

public sealed record DueLoad(IReadOnlyList<int> DueCounts, IReadOnlyCollection<int> SiblingDays)
{
    public static DueLoad None { get; } = new([], []);
}
