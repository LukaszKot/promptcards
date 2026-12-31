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

    public static readonly Error BatchSize = new("cards.batch-size", $"Send between 1 and {MaxCards} cards at a time.");

    public async ValueTask<Result<CreateCardsResult>> Handle(CreateCardsCommand command, CancellationToken cancellationToken)
    {
        if (command.Cards.Count is < 1 or > MaxCards)
        {
            return BatchSize;
        }

        var decks = await FindDecksAsync(command.Cards, cancellationToken);
        var drafts = command.Cards.Select(card => Parse(card, decks)).ToList();
        var valid = drafts.Where(draft => draft.IsSuccess).Select(draft => draft.Value).ToList();
        var existing = await FindExistingAsync(valid, cancellationToken);
        var end = await db.GetEndOfNewQueueAsync(cancellationToken);
        var now = timeProvider.GetUtcNow();
        var added = valid
            .Where(draft => !existing.ContainsKey(draft.Key))
            .DistinctBy(draft => draft.Key)
            .Select((draft, index) => Create(draft, new NewPosition(end.Value + index), now))
            .ToArray();

        return Result.Combine(added).OnSuccess(() =>
        {
            var created = added.Select(card => card.Value).ToDictionary(card => card.Draft);
            var known = existing.Concat(created.Values.Select(card => KeyValuePair.Create(card.Draft.Key, card.Card.Id))).ToDictionary();
            db.Cards.AddRange(created.Values.Select(card => card.Card));
            db.Prompts.AddRange(created.Values.SelectMany(card => card.Prompts));
            db.AuditEntries.AddRange(created.Values.Select(card => CardAudit.Created(card.Card, now)));

            return new CreateCardsResult([.. drafts.Select(draft => Describe(draft, created, known))]);
        });
    }

    private static CreateCardResult Describe(
        Result<Draft> draft, Dictionary<Draft, Created> created, Dictionary<(CardType, FirstFieldHash), CardId> known) =>
        draft.IsFailure ? new CreateCardResult(CreateCardResult.Invalid, Error: new CardProblem(draft.Error.Code, draft.Error.Message))
        : created.TryGetValue(draft.Value, out var card) ? new CreateCardResult(
            CreateCardResult.Created,
            card.Card.Id.Value,
            [.. card.Prompts.Select(prompt => new PromptReference(prompt.Id.Value, prompt.Ordinal.Value))])
        : new CreateCardResult(CreateCardResult.Duplicate, known[draft.Value.Key].Value);

    private Result<Draft> Parse(NewCard? card, HashSet<DeckId> decks)
    {
        var deckId = DeckId.Create(card?.DeckId ?? Guid.Empty)
            .OnSuccess(id => decks.Contains(id) ? (Result<DeckId>)id : CardQueries.UnknownDeck);
        var content = CardInput.ParseContent(card?.Type, card?.Fields);
        var tags = CardInput.ParseTags(card?.Tags);

        return Result.Combine(deckId, content, tags)
            .OnSuccess(() => PromptChanges.ForNew(content.Value, renderer, validator))
            .OnSuccess(changes => new Draft(deckId.Value, content.Value, tags.Value, changes.Created));
    }

    private Task<HashSet<DeckId>> FindDecksAsync(IReadOnlyList<NewCard?> cards, CancellationToken cancellationToken)
    {
        var ids = cards.Select(card => DeckId.Create(card?.DeckId ?? Guid.Empty))
            .Where(id => id.IsSuccess)
            .Select(id => id.Value)
            .Distinct()
            .ToList();

        return db.Decks.Where(deck => ids.Contains(deck.Id)).Select(deck => deck.Id).ToHashSetAsync(cancellationToken);
    }

    private async Task<Dictionary<(CardType, FirstFieldHash), CardId>> FindExistingAsync(List<Draft> drafts, CancellationToken cancellationToken)
    {
        var hashes = drafts.Select(draft => draft.Key.Hash).Distinct().ToList();
        var cards = await db.Cards
            .Where(card => hashes.Contains(card.FirstFieldHash))
            .Select(card => new { card.Id, card.Type, card.FirstFieldHash })
            .ToListAsync(cancellationToken);

        return cards.ToDictionary(card => (card.Type, card.FirstFieldHash), card => card.Id);
    }

    private Result<Created> Create(Draft draft, NewPosition position, DateTimeOffset now)
    {
        var card = Card.Create(user.Id, draft.DeckId, draft.Content, draft.Tags, CardSource.Ui, now);
        var prompts = draft.Prompts.Select(prompt => Prompt.Create(card, prompt.Ordinal, prompt.Content, position)).ToArray();

        return Result.Combine(prompts).OnSuccess(() => new Created(draft, card, [.. prompts.Select(prompt => prompt.Value)]));
    }

    private sealed record Draft(DeckId DeckId, CardContent Content, List<Tag> Tags, IReadOnlyList<RenderedPrompt> Prompts)
    {
        public (CardType Type, FirstFieldHash Hash) Key { get; } = (Content.Type, Content.Fields.HashFirstField(Content.Type));
    }

    private sealed record Created(Draft Draft, Card Card, IReadOnlyList<Prompt> Prompts);
}
