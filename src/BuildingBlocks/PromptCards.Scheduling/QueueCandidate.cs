namespace PromptCards.Scheduling;

public sealed record QueueCandidate(
    Guid PromptId,
    Guid CardId,
    Guid DeckId,
    int Ordinal,
    int? NewPosition,
    PromptState State,
    bool Suspended,
    DateTimeOffset? BuriedUntil,
    bool Trashed)
{
    public bool SiblingAnsweredToday { get; init; }
}
