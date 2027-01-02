using Mediator;

using Microsoft.EntityFrameworkCore;

using PromptCards.Identity.Contracts;
using PromptCards.Learning.Application.Search;
using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Application.Queries;

public sealed class SearchCardsHandler(ILearningDbContext db, IStudyDaySettingsProvider settingsProvider, TimeProvider timeProvider)
    : IQueryHandler<SearchCardsQuery, Result<SearchCardsResult>>
{
    public const int MaxLimit = 100;

    public const int MaxTags = 5;

    public static readonly Error LimitOutOfRangeError = new("search.limit-out-of-range", $"The limit must be between 1 and {MaxLimit}.");

    public static readonly Error TooManyTagsError = new("search.too-many-tags", $"A search can't have more than {MaxTags} tags.");

    public static readonly Error UnknownModeError = new("search.unknown-mode", $"The mode must be one of: {WireName.List<SearchMode>()}.");

    public static readonly Error UnknownSortError = new("search.unknown-sort", $"The sort must be one of: {WireName.List<SearchSort>()}.");

    public static readonly Error UnknownDirectionError = new(
        "search.unknown-direction", $"The direction must be one of: {WireName.List<SearchDirection>()}.");

    public static readonly Error UnknownTypeError = new("search.unknown-type", $"The type must be one of: {WireName.List<CardType>()}.");

    public static readonly Error UnknownStateError = new("search.unknown-state", $"The state must be one of: {WireName.List<SearchState>()}.");

    public async ValueTask<Result<SearchCardsResult>> Handle(SearchCardsQuery query, CancellationToken cancellationToken)
    {
        var decks = await db.GetDeckTreeAsync(cancellationToken);

        return await Parse(query, decks, timeProvider.GetUtcNow())
            .OnSuccessAsync(async Task<Result<SearchCardsResult>> (request) => await SearchAsync(request, decks, cancellationToken));
    }

    private static Result<Request> Parse(SearchCardsQuery query, DeckTree decks, DateTimeOffset now)
    {
        var filter = ParseFilter(query, decks);
        var mode = ParseName<SearchMode>(query.Mode, UnknownModeError);
        var sort = ParseName<SearchSort>(query.Sort, UnknownSortError);
        var direction = ParseName<SearchDirection>(query.Direction, UnknownDirectionError);
        var tags = query.Tags is { Count: > MaxTags } ? Result.Failure(TooManyTagsError) : Result.Success();
        var limit = query.Limit is >= 1 and <= MaxLimit ? Result.Success() : Result.Failure(LimitOutOfRangeError);

        return Result.Combine(filter, mode, sort, direction, tags, limit).OnSuccess(() =>
        {
            var request = new Request(filter.Value, mode.Value, sort.Value, direction.Value, query.Limit, null, now);

            return query.Cursor is { } value
                ? SearchCursor.Decode(value, mode.Value, sort.Value, direction.Value, now)
                    .OnSuccess(cursor => request with { Cursor = cursor, SearchedAt = cursor.SearchedAt })
                : request;
        });
    }

    private static Result<SearchFilter> ParseFilter(SearchCardsQuery query, DeckTree decks)
    {
        var text = SearchQuery.Parse(query.Query);
        var deck = query.DeckId is { } deckId
            ? decks.FindDeck(deckId).IsSuccess
                ? DeckId.Create(deckId).OnSuccess(SearchFilter (id) => new SearchFilter.InDeckWithId(id))
                : Deck.UnknownError
            : null;
        var tags = (query.Tags ?? []).Select(tag => Tag.Create(tag).OnSuccess(SearchFilter (parsed) => new SearchFilter.HasTag(parsed)));
        var type = query.Type is { } typeName
            ? ParseName<CardType>(typeName, UnknownTypeError).OnSuccess(SearchFilter (parsed) => new SearchFilter.HasType(parsed))
            : null;
        var state = query.State is { } stateName
            ? ParseName<SearchState>(stateName, UnknownStateError).OnSuccess(SearchFilter (parsed) => new SearchFilter.Is(parsed))
            : null;
        var added = query.AddedSince is { } time ? (Result<SearchFilter>)new SearchFilter.AddedSince(time) : null;
        Result<SearchFilter>[] filters = [.. new[] { text, deck, type, state, added }.OfType<Result<SearchFilter>>(), .. tags];

        return Result.Combine(filters).OnSuccess(SearchFilter () => new SearchFilter.All([.. filters.Select(filter => filter.Value)]));
    }

    private static Result<T> ParseName<T>(string name, Error unknownError)
        where T : struct, Enum => WireName.Parse<T>(name) is { } known ? known : unknownError;

    private static FoundCard Describe(Card card, IEnumerable<FoundPrompt> prompts) => new(
        card.Id.Value,
        card.DeckId.Value,
        WireName.Of(card.Type),
        new CardFieldSet(card.Fields.Front, card.Fields.Back, card.Fields.Text, card.Fields.Extra, card.Fields.AddReverse),
        [.. card.Tags.Select(tag => tag.Tag.Value).Order(StringComparer.OrdinalIgnoreCase)],
        card.CreatedAt,
        card.UpdatedAt,
        [.. prompts]);

    private static FoundPrompt Describe(PromptRow prompt, DateTimeOffset nextDayStart) => new(
        prompt.Id.Value,
        prompt.Ordinal.Value,
        WireName.Of(prompt.Schedule.State),
        prompt.Schedule.DueAt,
        prompt.Schedule.ScheduledDays.Value,
        prompt.Schedule.Reps.Value,
        prompt.Schedule.Lapses.Value,
        prompt.Schedule.Memory?.Stability,
        prompt.Schedule.Memory?.Difficulty,
        PromptValues.GetRetrievability(prompt.Schedule, nextDayStart),
        prompt.Overrides.Suspended,
        prompt.Overrides.BuriedUntil,
        prompt.Overrides.Flag.Value);

    private async Task<SearchCardsResult> SearchAsync(Request request, DeckTree decks, CancellationToken cancellationToken)
    {
        var calendar = await settingsProvider.GetCalendarAsync(cancellationToken);
        var nextDayStart = calendar.DayStart(calendar.StudyDay(request.SearchedAt).AddDays(1));
        var predicate = await new SearchCompiler(db, decks, calendar, request.SearchedAt).CompileAsync(request.Filter, cancellationToken);
        var page = await new SearchPager(
                request.Mode, request.Sort, request.Direction, request.Cursor, request.Limit, request.SearchedAt, nextDayStart)
            .LoadAsync(db.Prompts.AsNoTracking().Where(predicate), cancellationToken);

        return new SearchCardsResult(await LoadItemsAsync(request.Mode, page.Ids, nextDayStart, cancellationToken), page.Next?.Encode());
    }

    private async Task<IReadOnlyList<FoundCard>> LoadItemsAsync(
        SearchMode mode, IReadOnlyList<Guid> ids, DateTimeOffset nextDayStart, CancellationToken cancellationToken)
    {
        var wantedCards = mode == SearchMode.Cards ? ids.Select(id => CardId.Create(id).Value).ToList() : [];
        var wantedPrompts = mode == SearchMode.Prompts ? ids.Select(id => PromptId.Create(id).Value).ToList() : [];
        var prompts = await db.Prompts.AsNoTracking()
            .Where(prompt => wantedCards.Contains(prompt.CardId) || wantedPrompts.Contains(prompt.Id))
            .OrderBy(prompt => prompt.Ordinal)
            .Select(prompt => new PromptRow(prompt.Id, prompt.CardId, prompt.Ordinal, prompt.Schedule, prompt.Overrides))
            .ToListAsync(cancellationToken);
        var cardIds = prompts.Select(prompt => prompt.CardId).Distinct().ToList();
        var cards = await db.Cards.AsNoTracking()
            .Include(card => card.Tags)
            .Where(card => cardIds.Contains(card.Id))
            .ToDictionaryAsync(card => card.Id, cancellationToken);
        var found = prompts.Where(prompt => cards.ContainsKey(prompt.CardId))
            .ToLookup(prompt => mode == SearchMode.Cards ? prompt.CardId.Value : prompt.Id.Value);

        return
        [
            .. ids.Where(found.Contains).Select(id =>
                Describe(cards[found[id].First().CardId], found[id].Select(prompt => Describe(prompt, nextDayStart)))),
        ];
    }

    private sealed record Request(
        SearchFilter Filter,
        SearchMode Mode,
        SearchSort Sort,
        SearchDirection Direction,
        int Limit,
        SearchCursor? Cursor,
        DateTimeOffset SearchedAt);

    private sealed record PromptRow(PromptId Id, CardId CardId, PromptOrdinal Ordinal, PromptSchedule Schedule, PromptOverrides Overrides);
}
