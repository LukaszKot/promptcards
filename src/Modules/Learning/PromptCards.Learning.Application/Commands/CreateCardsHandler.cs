using Mediator;

using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.Services;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Results;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Application.Commands;

public sealed class CreateCardsHandler(
    ILearningDbContext db, UserContext user, IMarkdownRenderer renderer, IHtmlValidator validator, TimeProvider timeProvider)
    : ICommandHandler<CreateCardsCommand, Result<CreateCardsResult>>
{
    public const int MaxCards = 100;

    public static readonly Error BatchSizeError = new("cards.batch-size", $"Send between 1 and {MaxCards} cards at a time.");

    public async ValueTask<Result<CreateCardsResult>> Handle(CreateCardsCommand command, CancellationToken cancellationToken)
    {
        if (command.Cards.Count is < 1 or > MaxCards)
        {
            return BatchSizeError;
        }

        var decks = await FindDecksAsync(command.Cards, cancellationToken);
        var drafts = command.Cards.Select(card => Parse(card, decks)).ToList();
        var valid = drafts.Where(draft => draft.IsSuccess).Select(draft => draft.Value).ToList();
        var existing = await FindExistingAsync(valid, cancellationToken);
        var queue = await db.GetNewQueueAsync(cancellationToken);
        var now = timeProvider.GetUtcNow();
        var added = valid
            .Where(draft => !existing.ContainsKey(draft.Content.DuplicateKey))
            .DistinctBy(draft => draft.Content.DuplicateKey)
            .Select((draft, index) => Create(draft, queue.EndAfter(index), now))
            .ToArray();

        return Result.Combine(added).OnSuccess(() =>
        {
            var created = added.Select(card => card.Value).ToDictionary(card => card.Draft, card => card.Saved);
            var known = existing
                .Concat(created.Select(card => KeyValuePair.Create(card.Key.Content.DuplicateKey, card.Value.Card.Id)))
                .ToDictionary();
            db.Cards.AddRange(created.Values.Select(card => card.Card));
            db.Prompts.AddRange(created.Values.SelectMany(card => card.Prompts));

            return new CreateCardsResult([.. drafts.Select(draft => Describe(draft, created, known))]);
        });
    }

    private static CreateCardResult Describe(
        Result<Draft> draft, Dictionary<Draft, CardWithPrompts> created, Dictionary<DuplicateKey, CardId> known) =>
        draft.IsFailure ? new CreateCardResult(CreateCardResult.Invalid, Error: new CardProblem(draft.Error.Code, draft.Error.Message))
        : created.TryGetValue(draft.Value, out var card) ? new CreateCardResult(
            CreateCardResult.Created,
            card.Card.Id.Value,
            [.. card.Prompts.Select(prompt => new PromptReference(prompt.Id.Value, prompt.Ordinal.Value))])
        : new CreateCardResult(CreateCardResult.Duplicate, known[draft.Value.Content.DuplicateKey].Value);

    private Result<Draft> Parse(NewCard card, HashSet<DeckId> decks)
    {
        var deckId = DeckId.Create(card.DeckId)
            .OnSuccess(id => decks.Contains(id) ? (Result<DeckId>)id : CardQueries.UnknownDeckError);
        var content = CardInput.ParseContent(card.Type, card.Fields);
        var tags = CardInput.ParseTags(card.Tags);

        return Result.Combine(deckId, content, tags)
            .OnSuccess(() => PromptChanges.ForNew(content.Value, renderer, validator))
            .OnSuccess(changes => new Draft(deckId.Value, content.Value, tags.Value, changes.Created));
    }

    private Task<HashSet<DeckId>> FindDecksAsync(IReadOnlyList<NewCard> cards, CancellationToken cancellationToken)
    {
        var ids = cards.Select(card => DeckId.Create(card.DeckId))
            .Where(id => id.IsSuccess)
            .Select(id => id.Value)
            .Distinct()
            .ToList();

        return db.Decks.Where(deck => ids.Contains(deck.Id)).Select(deck => deck.Id).ToHashSetAsync(cancellationToken);
    }

    private async Task<Dictionary<DuplicateKey, CardId>> FindExistingAsync(List<Draft> drafts, CancellationToken cancellationToken)
    {
        var hashes = drafts.Select(draft => draft.Content.DuplicateKey.Hash).Distinct().ToList();
        var cards = await db.Cards
            .Where(card => hashes.Contains(card.FirstFieldHash))
            .Select(card => new { card.Id, card.Type, card.FirstFieldHash })
            .ToListAsync(cancellationToken);

        return cards.ToDictionary(card => new DuplicateKey(card.Type, card.FirstFieldHash), card => card.Id);
    }

    private Result<Created> Create(Draft draft, NewPosition position, DateTimeOffset now) =>
        Card.Create(user.Id, draft.DeckId, draft.Content, draft.Prompts, draft.Tags, CardSource.Ui, position, now)
            .OnSuccess(saved => new Created(draft, saved));

    private sealed record Draft(DeckId DeckId, CardContent Content, List<Tag> Tags, IReadOnlyList<RenderedPrompt> Prompts);

    private sealed record Created(Draft Draft, CardWithPrompts Saved);
}
