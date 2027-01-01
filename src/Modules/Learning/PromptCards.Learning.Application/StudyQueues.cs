using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Scheduling;

namespace PromptCards.Learning.Application;

public sealed class StudyQueues(
    DeckTree tree, IEnumerable<QueueDeck> decks, IEnumerable<QueueCandidate> candidates, DateTimeOffset now, StudyCalendar calendar)
{
    private readonly Dictionary<Guid, QueueDeck> _decks = decks.ToDictionary(deck => deck.Id);
    private readonly ILookup<Guid, QueueCandidate> _candidates = candidates.ToLookup(candidate => candidate.DeckId);

    public StudyQueue Build(Deck studied)
    {
        var ids = tree.GetSubtree(studied).Select(deck => deck.Id.Value).ToList();

        return QueueBuilder.Build(studied.Id.Value, ids.Select(id => _decks[id]), ids.SelectMany(id => _candidates[id]), now, calendar);
    }
}
