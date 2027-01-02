using PromptCards.Scheduling;

namespace PromptCards.Learning.Domain.ValueObjects;

public abstract record SearchFilter
{
    private SearchFilter()
    {
    }

    public sealed record All(IReadOnlyList<SearchFilter> Filters) : SearchFilter;

    public sealed record Any(IReadOnlyList<SearchFilter> Filters) : SearchFilter;

    public sealed record Not(SearchFilter Filter) : SearchFilter;

    public sealed record HasText(string Text) : SearchFilter;

    public sealed record InDeck(DeckPath Path) : SearchFilter;

    public sealed record InDeckWithId(DeckId DeckId) : SearchFilter;

    public sealed record HasTag(Tag Tag) : SearchFilter;

    public sealed record HasType(CardType Type) : SearchFilter;

    public sealed record Is(SearchState State) : SearchFilter;

    public sealed record HasFlag(PromptFlag Flag) : SearchFilter;

    public sealed record HasProperty(SearchProperty Property, SearchComparison Comparison, double Value) : SearchFilter;

    public sealed record DueIn(SearchComparison Comparison, int Days) : SearchFilter;

    public sealed record Added(int Days) : SearchFilter;

    public sealed record AddedSince(DateTimeOffset Time) : SearchFilter;

    public sealed record Edited(int Days) : SearchFilter;

    public sealed record Rated(int Days, Rating? Rating) : SearchFilter;
}
