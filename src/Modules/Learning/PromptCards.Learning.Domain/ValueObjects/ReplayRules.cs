using PromptCards.Scheduling;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record ReplayRules(
    SchedulingOptions Options, LeechAction LeechAction, StudyCalendar Calendar, Func<DateOnly, DueLoad> LoadOn);
