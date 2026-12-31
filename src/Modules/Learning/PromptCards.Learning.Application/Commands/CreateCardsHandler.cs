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

        var drafts = command.Cards.Select(Parse).ToList();
        var valid = drafts.Where(draft => draft.IsSuccess).Select(draft => draft.Value).ToList();
        var decks = await FindDecksAsync(valid, cancellationToken);
        var existing = command.AllowDuplicates ? [] : await FindExistingAsync(valid, cancellationToken);
        var position = await db.GetEndOfNewQueueAsync(cancellationToken);
        var now = timeProvider.GetUtcNow();
        var results = new List<CreateCardResult>();

        foreach (var draft in drafts)
        {
            if (draft.IsSuccess && existing.TryGetValue(draft.Value.Key, out var duplicate))
            {
                results.Add(new CreateCardResult(CreateCardResult.Duplicate, duplicate.Value));
                continue;
            }

            var created = draft
                .OnSuccess(value => decks.Contains(value.DeckId) ? draft : CardQueries.UnknownDeck)
                .OnSuccess(value => Create(value, position, now));
            if (created.IsFailure)
            {
                results.Add(new CreateCardResult(CreateCardResult.Invalid, Error: new CardProblem(created.Error.Code, created.Error.Message)));
                continue;
            }

            var (card, prompts) = created.Value;
            results.Add(new CreateCardResult(
                CreateCardResult.Created, card.Id.Value, [.. prompts.Select(prompt => new PromptReference(prompt.Id.Value, prompt.Ordinal.Value))]));
            position = new NewPosition(position.Value + 1);
            if (!command.AllowDuplicates)
            {
                existing.Add(draft.Value.Key, card.Id);
            }
        }

        return new CreateCardsResult(results);
    }

    private static Result<Draft> Parse(NewCard card)
    {
        var deckId = DeckId.Create(card.DeckId);
        var content = CardInput.ParseType(card.Type).OnSuccess(type => CardContent.Create(type, CardInput.ToFields(card.Fields)));
        var tags = CardInput.ParseTags(card.Tags);

        return Result.Combine(deckId, content, tags).OnSuccess(() => new Draft(deckId.Value, content.Value, tags.Value));
    }

    private Task<HashSet<DeckId>> FindDecksAsync(List<Draft> drafts, CancellationToken cancellationToken)
    {
        var ids = drafts.Select(draft => draft.DeckId).Distinct().ToList();

        return db.Decks.Where(deck => ids.Contains(deck.Id)).Select(deck => deck.Id).ToHashSetAsync(cancellationToken);
    }

    private async Task<Dictionary<(CardType, FirstFieldHash), CardId>> FindExistingAsync(List<Draft> drafts, CancellationToken cancellationToken)
    {
        var hashes = drafts.Select(draft => draft.Key.Hash).Distinct().ToList();
        var cards = await db.Cards
            .Where(card => hashes.Contains(card.FirstFieldHash))
            .OrderBy(card => card.CreatedAt)
            .Select(card => new { card.Id, card.Type, card.FirstFieldHash })
            .ToListAsync(cancellationToken);

        return cards.GroupBy(card => (card.Type, card.FirstFieldHash)).ToDictionary(group => group.Key, group => group.First().Id);
    }

    private Result<(Card Card, IReadOnlyList<Prompt> Prompts)> Create(Draft draft, NewPosition position, DateTimeOffset now) =>
        PromptChanges.ForNew(draft.Content, renderer, validator).OnSuccess(changes =>
        {
            var card = Card.Create(user.Id, draft.DeckId, draft.Content, draft.Tags, CardSource.Ui, now);
            var prompts = changes.Created.Select(prompt => Prompt.Create(card, prompt.Ordinal, prompt.Content, position)).ToArray();

            return Result.Combine(prompts).OnSuccess((Card, IReadOnlyList<Prompt>) () =>
            {
                Prompt[] created = [.. prompts.Select(prompt => prompt.Value)];
                db.Cards.Add(card);
                db.Prompts.AddRange(created);
                db.AuditEntries.Add(CardAudit.Created(card, now));

                return (card, created);
            });
        });

    private sealed record Draft(DeckId DeckId, CardContent Content, List<Tag> Tags)
    {
        public (CardType Type, FirstFieldHash Hash) Key { get; } = (Content.Type, Content.Fields.HashFirstField(Content.Type));
    }
}
