using Mediator;

using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.Services;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Application.Commands;

public sealed class UpdateCardHandler(ILearningDbContext db, IMarkdownRenderer renderer, IHtmlValidator validator, TimeProvider timeProvider)
    : ICommandHandler<UpdateCardCommand, Result<UpdateCardResult>>
{
    public static readonly Error Changed = new("card.changed", "The card was changed after you read it.", ErrorType.Conflict);

    public static readonly Error Duplicate = new(
        "card.duplicate", "Another card of this type already has the same first field.", ErrorType.Conflict);

    public async ValueTask<Result<UpdateCardResult>> Handle(UpdateCardCommand command, CancellationToken cancellationToken)
    {
        var rendersAgain = command.Type is not null || command.Fields is not null;
        var prompts = rendersAgain ? await CardId.Create(command.Id).OnSuccessAsync(id => LoadPromptsAsync(id, cancellationToken)) : null;
        var card = await db.FindCardAsync(command.Id, cancellationToken);
        var edit = card
            .OnSuccess(found => (command.ExpectedUpdatedAt ?? found.UpdatedAt) == found.UpdatedAt ? card : Changed)
            .OnSuccess(found => Parse(found, command));
        var inKnownDeck = await edit.OnSuccessAsync(value => CheckDeckAsync(value, cancellationToken));
        var unique = await inKnownDeck.OnSuccessAsync(value => CheckDuplicateAsync(command.Id, value, cancellationToken));

        return await unique.OnSuccessAsync(value => ApplyAsync(card.Value, value, prompts?.Value, cancellationToken));
    }

    private static Result<Edit> Parse(Card card, UpdateCardCommand command)
    {
        var deckId = command.DeckId is { } id ? DeckId.Create(id) : card.DeckId;
        var type = command.Type is null ? card.Type : CardInput.ParseType(command.Type);
        var content = type.OnSuccess(value =>
            CardContent.Create(value, command.Fields is null ? card.Fields : CardInput.ToFields(command.Fields)));
        var tags = command.Tags is null ? card.Tags.Select(tag => tag.Tag).ToList() : CardInput.ParseTags(command.Tags);

        return Result.Combine(deckId, content, tags).OnSuccess(() => new Edit(deckId.Value, content.Value, tags.Value));
    }

    private async Task<Result<Edit>> CheckDeckAsync(Edit edit, CancellationToken cancellationToken) =>
        await db.Decks.AnyAsync(deck => deck.Id == edit.DeckId, cancellationToken) ? edit : CardQueries.UnknownDeck;

    private async Task<Result<Edit>> CheckDuplicateAsync(Guid cardId, Edit edit, CancellationToken cancellationToken) =>
        await db.FindDuplicateAsync(edit.Content, cardId, cancellationToken) is null ? edit : Duplicate;

    private async Task<Result<UpdateCardResult>> ApplyAsync(
        Card card, Edit edit, Dictionary<PromptOrdinal, Prompt>? prompts, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var before = CardAudit.Describe(card);
        var updatedAt = card.UpdatedAt;
        var result = prompts is null
            ? new UpdateCardResult(updatedAt, [], [], [])
            : await ChangePromptsAsync(card, edit.Content, prompts, now, cancellationToken);

        return result.OnSuccess(changed =>
        {
            card.ChangeContent(edit.Content, now);
            card.MoveTo(edit.DeckId, now);
            card.ReplaceTags(edit.Tags, now);
            if (card.UpdatedAt != updatedAt)
            {
                db.AuditEntries.Add(CardAudit.Updated(card, before, now));
            }

            return changed with { UpdatedAt = card.UpdatedAt };
        });
    }

    private async Task<Result<UpdateCardResult>> ChangePromptsAsync(
        Card card, CardContent content, Dictionary<PromptOrdinal, Prompt> prompts, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var front = await db.GetFrontOfNewQueueAsync(cancellationToken);
        var end = await db.GetEndOfNewQueueAsync(cancellationToken);

        return CardContent.Create(card.Type, card.Fields)
            .OnSuccess(current => PromptChanges.Between(current, content, renderer, validator))
            .OnSuccess(changes => Matches(changes, prompts.Keys) ? changes : (Result<PromptChanges>)Changed)
            .OnSuccess(changes =>
            {
                var resets = changes.Reset.Select(prompt => prompts[prompt.Ordinal].Reset(prompt.Content, front, now)).ToArray();
                var created = changes.Created.Select(prompt => Prompt.Create(card, prompt.Ordinal, prompt.Content, end)).ToArray();
                var removed = changes.Removed.Select(ordinal => prompts[ordinal]).ToList();
                changes.Unchanged.ToList().ForEach(prompt => prompts[prompt.Ordinal].Refresh(prompt.Content));

                return Result.Combine([.. resets, .. created]).OnSuccess(() =>
                {
                    var added = created.Select(prompt => prompt.Value).ToList();
                    db.Append(resets.Select(reset => reset.Value));
                    db.Prompts.AddRange(added);
                    db.Prompts.RemoveRange(removed);

                    return new UpdateCardResult(
                        card.UpdatedAt, Refer(changes.Reset.Select(prompt => prompts[prompt.Ordinal])), Refer(added), Refer(removed));
                });
            });
    }

    private static bool Matches(PromptChanges changes, IEnumerable<PromptOrdinal> stored) =>
        changes.Reset.Concat(changes.Unchanged).Select(prompt => prompt.Ordinal).Concat(changes.Removed).ToHashSet().SetEquals(stored);

    private async Task<Result<Dictionary<PromptOrdinal, Prompt>>> LoadPromptsAsync(CardId cardId, CancellationToken cancellationToken) =>
        await db.Prompts.Where(prompt => prompt.CardId == cardId).ToDictionaryAsync(prompt => prompt.Ordinal, cancellationToken);

    private static List<PromptReference> Refer(IEnumerable<Prompt> prompts) =>
        [.. prompts.Select(prompt => new PromptReference(prompt.Id.Value, prompt.Ordinal.Value))];

    private sealed record Edit(DeckId DeckId, CardContent Content, List<Tag> Tags);
}
