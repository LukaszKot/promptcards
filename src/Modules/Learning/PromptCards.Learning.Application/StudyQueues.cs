using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Scheduling;

namespace PromptCards.Learning.Application;

public sealed class StudyQueues(
    DeckTree tree, IEnumerable<QueueDeck> decks, IEnumerable<QueueCandidate> candidates, DateTimeOffset now, StudyCalendar calendar)
{
    private readonly Dictionary<Guid, QueueDeck> _decks = decks.ToDictionary(deck => deck.Id);
    private readonly ILookup<Guid, QueueCandidate> _candidates = candidates.ToLookup(candidate => candidate.DeckId);

    public StudyCalendar Calendar { get; } = calendar;

    public StudyQueue Build(Deck studied)
    {
        var (subtree, prompts) = Select(studied);

        return QueueBuilder.Build(studied.Id.Value, subtree, prompts, now, Calendar);
    }

    public IReadOnlyList<DayQueue> BuildDays(Deck studied, int days)
    {
        var (subtree, prompts) = Select(studied);

        return QueueBuilder.BuildDays(studied.Id.Value, subtree, prompts, now, Calendar, days);
    }

    private (List<QueueDeck> Decks, List<QueueCandidate> Candidates) Select(Deck studied)
    {
        var ids = tree.GetSubtree(studied).Select(deck => deck.Id.Value).ToList();

        return ([.. ids.Select(id => _decks[id])], [.. ids.SelectMany(id => _candidates[id])]);
    }
}
