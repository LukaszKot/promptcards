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
    public static readonly Error DuplicateError = new(
        "card.duplicate", "Another card of this type already has the same first field.", ErrorType.Conflict);

    public async ValueTask<Result<UpdateCardResult>> Handle(UpdateCardCommand command, CancellationToken cancellationToken)
    {
        var rendersAgain = command.Type is not null || command.Fields is not null;
        var prompts = rendersAgain ? await CardId.Create(command.Id).OnSuccessAsync(id => LoadPromptsAsync(id, cancellationToken)) : null;
        var card = await db.FindCardAsync(command.Id, cancellationToken);
        var edit = card.OnSuccess(found =>
            found.CheckNotChangedSince(command.ExpectedUpdatedAt).OnSuccess(() => Parse(found, command)));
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
        await db.Decks.AnyAsync(deck => deck.Id == edit.DeckId, cancellationToken) ? edit : CardQueries.UnknownDeckError;

    private async Task<Result<Edit>> CheckDuplicateAsync(Guid cardId, Edit edit, CancellationToken cancellationToken) =>
        await db.FindDuplicateAsync(edit.Content, cardId, cancellationToken) is null ? edit : DuplicateError;

    private async Task<Result<UpdateCardResult>> ApplyAsync(Card card, Edit edit, List<Prompt>? prompts, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        if (prompts is null)
        {
            card.Organise(edit.DeckId, edit.Tags, now);
            return new UpdateCardResult(card.UpdatedAt, [], [], []);
        }

        var queue = await db.GetNewQueueAsync(cancellationToken);

        return card.Edit(edit.Content, edit.DeckId, edit.Tags, prompts, queue, renderer, validator, now).OnSuccess(changed =>
        {
            db.Append(changed.ResetEvents);
            db.Prompts.AddRange(changed.Created);
            db.Prompts.RemoveRange(changed.Removed);

            return new UpdateCardResult(card.UpdatedAt, Refer(changed.Reset), Refer(changed.Created), Refer(changed.Removed));
        });
    }

    private async Task<Result<List<Prompt>>> LoadPromptsAsync(CardId cardId, CancellationToken cancellationToken) =>
        await db.Prompts.Where(prompt => prompt.CardId == cardId).ToListAsync(cancellationToken);

    private static List<PromptReference> Refer(IEnumerable<Prompt> prompts) =>
        [.. prompts.Select(prompt => new PromptReference(prompt.Id.Value, prompt.Ordinal.Value))];

    private sealed record Edit(DeckId DeckId, CardContent Content, List<Tag> Tags);
}
