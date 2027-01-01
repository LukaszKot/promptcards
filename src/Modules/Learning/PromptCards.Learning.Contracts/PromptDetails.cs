namespace PromptCards.Learning.Contracts;

public sealed record PromptDetails(
    Guid Id,
    int Ordinal,
    int ContentVersion,
    string Question,
    string Answer,
    string State,
    DateTimeOffset? DueAt,
    int ScheduledDays,
    int Reps,
    int Lapses,
    bool Suspended,
    DateTimeOffset? BuriedUntil,
    int Flag);
