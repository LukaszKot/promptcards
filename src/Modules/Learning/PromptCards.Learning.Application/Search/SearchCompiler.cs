using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Scheduling;

namespace PromptCards.Learning.Application.Search;

internal sealed class SearchCompiler(ILearningDbContext db, DeckTree decks, StudyCalendar calendar, DateTimeOffset now)
{
    private readonly DateOnly _today = calendar.StudyDay(now);
    private List<Tag>? _tags;

    public async Task<Expression<Func<Prompt, bool>>> CompileAsync(SearchFilter filter, CancellationToken cancellationToken)
    {
        return filter switch
        {
            SearchFilter.All { Filters: [] } => prompt => true,
            SearchFilter.All all => (await CompileManyAsync(all.Filters)).Aggregate((left, right) => left.And(right)),
            SearchFilter.Any any => (await CompileManyAsync(any.Filters)).Aggregate((left, right) => left.Or(right)),
            SearchFilter.Not not => (await CompileAsync(not.Filter, cancellationToken)).Not(),
            SearchFilter.HasText { Text: var text } => prompt => prompt.Card.SearchText.Contains(text),
            SearchFilter.InDeck deck => IsInDeck(decks.Find(deck.Path)),
            SearchFilter.InDeckWithId deck => IsInDeck(decks.Find(deck.DeckId)),
            SearchFilter.HasTag { Tag: var tag } => HasAnyTag([.. (await GetTagsAsync(cancellationToken)).Where(tag.Includes)]),
            SearchFilter.HasType { Type: var type } => prompt => prompt.Card.Type == type,
            SearchFilter.Is { State: var state } => IsIn(state),
            SearchFilter.HasFlag { Flag: var flag } => prompt => prompt.Overrides.Flag == flag,
            SearchFilter.HasProperty property => ValueOf(property.Property).Then(Compare(property.Comparison, property.Value)),
            SearchFilter.DueIn due => IsDueIn(due.Comparison, due.Days),
            SearchFilter.Added { Days: var days } => IsAddedSince(StartOfLast(days)),
            SearchFilter.AddedSince { Time: var time } => IsAddedSince(time),
            SearchFilter.Edited { Days: var days } => IsEditedSince(StartOfLast(days)),
            SearchFilter.Rated rated => IsRatedSince(StartOfLast(rated.Days), rated.Rating),
            _ => throw new ArgumentOutOfRangeException(nameof(filter), filter, "Unknown search filter."),
        };

        async Task<List<Expression<Func<Prompt, bool>>>> CompileManyAsync(IEnumerable<SearchFilter> filters)
        {
            var compiled = new List<Expression<Func<Prompt, bool>>>();
            foreach (var item in filters)
            {
                compiled.Add(await CompileAsync(item, cancellationToken));
            }

            return compiled;
        }
    }

    private static Expression<Func<Prompt, bool>> HasAnyTag(List<Tag> tags) => prompt => prompt.Card.Tags.Any(own => tags.Contains(own.Tag));

    private static Expression<Func<Prompt, bool>> IsAddedSince(DateTimeOffset since) => prompt => prompt.Card.CreatedAt >= since;

    private static Expression<Func<Prompt, bool>> IsEditedSince(DateTimeOffset since) => prompt => prompt.Card.UpdatedAt >= since;

    private static Expression<Func<double?, bool>> Compare(SearchComparison comparison, double expected) => comparison switch
    {
        SearchComparison.Equal => value => value != null && value == expected,
        SearchComparison.NotEqual => value => value != null && value != expected,
        SearchComparison.Less => value => value != null && value < expected,
        SearchComparison.AtMost => value => value != null && value <= expected,
        SearchComparison.Greater => value => value != null && value > expected,
        _ => value => value != null && value >= expected,
    };

    private Expression<Func<Prompt, bool>> IsInDeck(Deck? deck)
    {
        var deckIds = deck is null ? [] : decks.GetSubtree(deck).Select(item => item.Id).ToList();

        return prompt => deckIds.Contains(prompt.Card.DeckId);
    }

    private Expression<Func<Prompt, double?>> ValueOf(SearchProperty property) => property switch
    {
        SearchProperty.Interval => PromptValues.Interval,
        SearchProperty.Lapses => PromptValues.Lapses,
        SearchProperty.Reps => PromptValues.Reps,
        SearchProperty.Stability => PromptValues.Stability,
        SearchProperty.Difficulty => PromptValues.Difficulty,
        _ => PromptValues.RetrievabilityOn(calendar.DayStart(_today.AddDays(1))),
    };

    private Expression<Func<Prompt, bool>> IsIn(SearchState state)
    {
        var tomorrow = calendar.DayStart(_today.AddDays(1));

        return state switch
        {
            SearchState.New => prompt => prompt.Schedule.State == PromptPhase.New,
            SearchState.Learn => prompt => prompt.Schedule.State == PromptPhase.Learning || prompt.Schedule.State == PromptPhase.Relearning,
            SearchState.Review => prompt => prompt.Schedule.State == PromptPhase.Review,
            SearchState.Due => prompt => prompt.Schedule.DueAt != null
                && prompt.Schedule.DueAt < tomorrow
                && !prompt.Overrides.Suspended
                && (prompt.Overrides.BuriedUntil == null || prompt.Overrides.BuriedUntil <= now),
            SearchState.Suspended => prompt => prompt.Overrides.Suspended,
            SearchState.Buried => prompt => prompt.Overrides.BuriedUntil != null && prompt.Overrides.BuriedUntil > now,
            _ => prompt => prompt.Card.Tags.Any(own => own.Tag == Tag.Leech),
        };
    }

    private Expression<Func<Prompt, bool>> IsDueIn(SearchComparison comparison, int days)
    {
        var (start, end) = (calendar.DayStart(_today.AddDays(days)), calendar.DayStart(_today.AddDays(days + 1)));

        return comparison switch
        {
            SearchComparison.Equal => prompt => prompt.Schedule.DueAt != null && prompt.Schedule.DueAt >= start && prompt.Schedule.DueAt < end,
            SearchComparison.NotEqual => prompt => prompt.Schedule.DueAt != null && (prompt.Schedule.DueAt < start || prompt.Schedule.DueAt >= end),
            SearchComparison.Less => prompt => prompt.Schedule.DueAt != null && prompt.Schedule.DueAt < start,
            SearchComparison.AtMost => prompt => prompt.Schedule.DueAt != null && prompt.Schedule.DueAt < end,
            SearchComparison.Greater => prompt => prompt.Schedule.DueAt != null && prompt.Schedule.DueAt >= end,
            _ => prompt => prompt.Schedule.DueAt != null && prompt.Schedule.DueAt >= start,
        };
    }

    private Expression<Func<Prompt, bool>> IsRatedSince(DateTimeOffset since, Rating? rating)
    {
        var answers = db.ReviewEvents
            .Where(answer => answer.Kind == ReviewKind.Learn || answer.Kind == ReviewKind.Review || answer.Kind == ReviewKind.Relearn)
            .Where(answer => answer.AnsweredAt >= since && (rating == null || answer.Rating == rating));

        return prompt => answers.Any(answer => answer.PromptId == prompt.Id);
    }

    private DateTimeOffset StartOfLast(int days) => calendar.DayStart(_today.AddDays(1 - days));

    private async Task<List<Tag>> GetTagsAsync(CancellationToken cancellationToken) =>
        _tags ??= await db.Cards.SelectMany(card => card.Tags).Select(own => own.Tag).Distinct().ToListAsync(cancellationToken);
}
