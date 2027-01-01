namespace PromptCards.Learning.Contracts;

public sealed record StudyPack(
    Guid PackId,
    DateTimeOffset GeneratedAt,
    DateOnly StudyDay,
    DateTimeOffset ExpiresAt,
    StudyPackCounts Counts,
    IReadOnlyList<StudyPackItem> Queue,
    IReadOnlyList<StudyPackItem> Learning);
