namespace PromptCards.Scheduling;

public sealed record DayQueue(DateOnly StudyDay, DateTimeOffset StartsAt, StudyQueue Queue);
