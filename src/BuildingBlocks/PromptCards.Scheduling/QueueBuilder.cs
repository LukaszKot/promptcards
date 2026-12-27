namespace PromptCards.Scheduling;

public static class QueueBuilder
{
    public static readonly TimeSpan LearnAheadLimit = TimeSpan.FromMinutes(20);

    public static StudyQueue Build(
        Guid studiedDeckId,
        IEnumerable<QueueDeck> decks,
        IEnumerable<QueueCandidate> candidates,
        DateTimeOffset now,
        StudyCalendar calendar) => throw new NotImplementedException();
}
