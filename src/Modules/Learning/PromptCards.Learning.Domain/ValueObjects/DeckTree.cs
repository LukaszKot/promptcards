using PromptCards.Learning.Domain.Aggregates;
using PromptCards.SharedKernel.Results;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed class DeckTree
{
    private readonly Dictionary<DeckId, Deck> _decks;
    private readonly ILookup<DeckId?, Deck> _children;

    public DeckTree(IReadOnlyCollection<Deck> decks)
    {
        _decks = decks.ToDictionary(deck => deck.Id);
        _children = decks.OrderBy(deck => deck.Name.Value, StringComparer.InvariantCultureIgnoreCase).ToLookup(deck => deck.ParentId);
    }

    public Deck? Find(DeckId id) => _decks.GetValueOrDefault(id);

    public Deck? Find(DeckPath path) => FindExisting(path) is var found && found.Count == path.Names.Count ? found[^1] : null;

    public IReadOnlyList<Deck> InOrder() => Walk(_children[null]);

    public IReadOnlyList<Deck> GetSubtree(Deck root) => Walk([root]);

    public Result<IReadOnlyList<Deck>> Create(
        UserId userId, DeckPath path, PresetId? presetId, string? description, Preset defaultPreset, DateTimeOffset now)
    {
        var existing = FindExisting(path);
        if (existing.Count == path.Names.Count)
        {
            return Deck.NameTakenError;
        }

        var created = new List<Deck>();
        var parentId = existing.LastOrDefault()?.Id;
        foreach (var name in path.Names.Skip(existing.Count))
        {
            var isLast = existing.Count + created.Count == path.Names.Count - 1;
            var deck = Deck.Create(
                userId, parentId, name, isLast && presetId is not null ? presetId : defaultPreset.Id, isLast ? description : null, now);
            created.Add(deck);
            parentId = deck.Id;
        }

        return created;
    }

    public Result Update(Deck deck, DeckSnapshot changed, DateTimeOffset now)
    {
        var check = CheckParent(deck, changed.ParentId).OnSuccess(() => CheckName(deck, changed));

        return check.OnSuccess(() => deck.Update(changed, now));
    }

    public Result<IReadOnlyList<Deck>> GetDeletable(Deck deck)
    {
        var subtree = Walk([deck]);

        return subtree.Any(item => item.IsDefault) ? Deck.DefaultError : subtree;
    }

    private List<Deck> FindExisting(DeckPath path)
    {
        var existing = new List<Deck>();
        while (existing.Count < path.Names.Count && FindChild(existing.LastOrDefault()?.Id, path.Names[existing.Count]) is { } deck)
        {
            existing.Add(deck);
        }

        return existing;
    }

    private Deck? FindChild(DeckId? parentId, DeckName name) =>
        _children[parentId].FirstOrDefault(deck => string.Equals(deck.Name.Value, name.Value, StringComparison.OrdinalIgnoreCase));

    private Result CheckParent(Deck deck, DeckId? parentId) =>
        parentId is null || parentId == deck.ParentId ? Result.Success()
        : !_decks.ContainsKey(parentId) ? Result.Failure(Deck.UnknownError)
        : GetSubtree(deck).Any(item => item.Id == parentId) ? Result.Failure(Deck.CycleError)
        : Result.Success();

    private Result CheckName(Deck deck, DeckSnapshot changed) =>
        FindChild(changed.ParentId, changed.Name) is { } sibling && sibling != deck ? Result.Failure(Deck.NameTakenError) : Result.Success();

    private List<Deck> Walk(IEnumerable<Deck> roots)
    {
        var (found, seen) = (new List<Deck>(), new HashSet<DeckId>());
        var pending = new Stack<Deck>(roots.Reverse());
        while (pending.TryPop(out var deck))
        {
            if (seen.Add(deck.Id))
            {
                found.Add(deck);
                _children[deck.Id].Reverse().ToList().ForEach(pending.Push);
            }
        }

        return found;
    }
}
