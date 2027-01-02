namespace PromptCards.Learning.Contracts;

public sealed record FoundPrompt(
    Guid Id,
    int Ordinal,
    string State,
    DateTimeOffset? DueAt,
    int ScheduledDays,
    int Reps,
    int Lapses,
    double? Stability,
    double? Difficulty,
    double? Retrievability,
    bool Suspended,
    DateTimeOffset? BuriedUntil,
    int Flag);
