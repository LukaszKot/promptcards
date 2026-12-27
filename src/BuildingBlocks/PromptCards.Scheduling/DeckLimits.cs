namespace PromptCards.Scheduling;

internal sealed class DeckLimits
{
    private readonly Dictionary<Guid, Node> _nodes;
    private readonly Guid _studiedDeckId;

    public DeckLimits(Guid studiedDeckId, IEnumerable<QueueDeck> decks)
    {
        _studiedDeckId = studiedDeckId;
        _nodes = decks.ToDictionary(d => d.Id, d => new Node(d));

        foreach (var deck in _nodes.Values.Select(n => n.Deck))
        {
            foreach (var node in PathFrom(deck.Id))
            {
                node.UseNew(deck.NewDone);
                node.Reviews -= deck.ReviewsDone;
            }
        }
    }

    public QueueOptions OptionsOf(Guid deckId) => _nodes[deckId].Deck.Options;

    public bool HasRoomForNew(Guid deckId) => PathFrom(deckId).All(n => n.HasRoomForNew);

    public bool HasRoomForReview(Guid deckId) => PathFrom(deckId).All(n => n.Reviews > 0);

    public void TakeNew(Guid deckId)
    {
        foreach (var node in PathFrom(deckId))
        {
            node.UseNew(1);
        }
    }

    public void TakeReview(Guid deckId)
    {
        foreach (var node in PathFrom(deckId))
        {
            node.Reviews--;
        }
    }

    private IEnumerable<Node> PathFrom(Guid deckId)
    {
        var node = _nodes[deckId];
        yield return node;

        while (node.Deck.Id != _studiedDeckId)
        {
            node = _nodes[node.Deck.ParentId!.Value];
            yield return node;
        }
    }

    private sealed class Node(QueueDeck deck)
    {
        public QueueDeck Deck { get; } = deck;

        public int Reviews { get; set; } = deck.Options.ReviewsPerDay;

        private int New { get; set; } = deck.Options.NewPerDay;

        public bool HasRoomForNew => New > 0 && (Deck.Options.NewIgnoresReviewLimit || Reviews > 0);

        public void UseNew(int count)
        {
            New -= count;
            if (!Deck.Options.NewIgnoresReviewLimit)
            {
                Reviews -= count;
            }
        }
    }
}
