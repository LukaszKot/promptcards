using System.Linq.Expressions;
using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Domain.Aggregates;

namespace PromptCards.Learning.Application.Search;

internal sealed class SearchPager(
    SearchMode mode, SearchSort sort, SearchDirection direction, SearchCursor? cursor, int limit, DateTimeOffset searchedAt, DateTimeOffset nextDayStart)
{
    private bool IsAscending => direction == SearchDirection.Asc;

    public Task<SearchPage> LoadAsync(IQueryable<Prompt> prompts, CancellationToken cancellationToken)
    {
        var lastTime = IsAscending ? DateTimeOffset.MaxValue : DateTimeOffset.MinValue;

        return sort switch
        {
            SearchSort.Created => LoadAsync(prompts, prompt => prompt.Card.CreatedAt, cancellationToken),
            SearchSort.Updated => LoadAsync(prompts, prompt => prompt.Card.UpdatedAt, cancellationToken),
            SearchSort.Due => LoadAsync(prompts, prompt => prompt.Schedule.DueAt ?? lastTime, cancellationToken),
            SearchSort.Interval => LoadNumbersAsync(PromptValues.Interval),
            SearchSort.Lapses => LoadNumbersAsync(PromptValues.Lapses),
            SearchSort.Stability => LoadNumbersAsync(PromptValues.Stability),
            SearchSort.Difficulty => LoadNumbersAsync(PromptValues.Difficulty),
            _ => LoadNumbersAsync(PromptValues.RetrievabilityOn(nextDayStart)),
        };

        Task<SearchPage> LoadNumbersAsync(Expression<Func<Prompt, double?>> value)
        {
            var lastNumber = IsAscending ? double.MaxValue : double.MinValue;

            return LoadAsync(prompts, value.Then(number => number ?? lastNumber), cancellationToken);
        }
    }

    private static Expression<Func<Row<TKey>, bool>> After<TKey>(TKey key, Guid id, bool isAscending)
    {
        Expression<Func<Row<TKey>, TKey>> rowKey = row => row.Key;
        Expression<Func<TKey>> lastKey = () => key;
        Expression<Func<Row<TKey>, bool>> isFurther = isAscending ? row => row.Id.CompareTo(id) > 0 : row => row.Id.CompareTo(id) < 0;
        var isPast = isAscending ? Expression.GreaterThan(rowKey.Body, lastKey.Body) : Expression.LessThan(rowKey.Body, lastKey.Body);
        var isTied = Expression.Equal(rowKey.Body, lastKey.Body);

        return ToPredicate(isPast).Or(ToPredicate(isTied).And(isFurther));

        Expression<Func<Row<TKey>, bool>> ToPredicate(Expression body) => Expression.Lambda<Func<Row<TKey>, bool>>(body, rowKey.Parameters);
    }

    private async Task<SearchPage> LoadAsync<TKey>(
        IQueryable<Prompt> prompts, Expression<Func<Prompt, TKey>> key, CancellationToken cancellationToken)
    {
        var rows = mode == SearchMode.Cards
            ? ToRows(prompts.GroupBy(prompt => prompt.CardId, key))
            : ToRows(prompts.GroupBy(prompt => prompt.Id, key));
        if (cursor is not null)
        {
            rows = rows.Where(After(cursor.Key.Deserialize<TKey>()!, cursor.Id, IsAscending));
        }

        var sorted = IsAscending
            ? rows.OrderBy(row => row.Key).ThenBy(row => row.Id)
            : rows.OrderByDescending(row => row.Key).ThenByDescending(row => row.Id);
        var found = await sorted.Take(limit + 1).ToListAsync(cancellationToken);
        var page = found.Take(limit).ToList();

        return new SearchPage(
            [.. page.Select(row => row.Id)],
            found.Count > limit
                ? new SearchCursor(mode, sort, direction, searchedAt, JsonSerializer.SerializeToElement(page[^1].Key), page[^1].Id)
                : null);
    }

    private IQueryable<Row<TKey>> ToRows<TId, TKey>(IQueryable<IGrouping<TId, TKey>> groups) => IsAscending
        ? groups.Select(group => new Row<TKey> { Id = (Guid)(object)group.Key!, Key = group.Min()! })
        : groups.Select(group => new Row<TKey> { Id = (Guid)(object)group.Key!, Key = group.Max()! });

    private sealed class Row<TKey>
    {
        public required Guid Id { get; init; }

        public required TKey Key { get; init; }
    }
}
