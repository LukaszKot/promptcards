namespace PromptCards.Scheduling;

public static class OutcomeTree
{
    public const int Depth = 3;

    public static OutcomeSet Build(
        Guid promptId,
        PromptState state,
        DateTimeOffset answeredAt,
        SchedulingOptions options,
        StudyCalendar calendar,
        DueLoad load) => throw new NotImplementedException();
}
