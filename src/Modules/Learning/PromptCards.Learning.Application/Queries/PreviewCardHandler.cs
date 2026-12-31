using Mediator;

using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.Services;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Application.Queries;

public sealed class PreviewCardHandler(ILearningDbContext db, IMarkdownRenderer renderer, IHtmlValidator validator)
    : IQueryHandler<PreviewCardQuery, Result<CardPreview>>
{
    public async ValueTask<Result<CardPreview>> Handle(PreviewCardQuery query, CancellationToken cancellationToken) =>
        await CardInput.ParseContent(query.Type, query.Fields).OnSuccessAsync(async Task<Result<CardPreview>> (content) =>
        {
            var changes = query.CardId is { } id
                ? (await db.FindCardAsync(id, cancellationToken)).OnSuccess(card => Compare(card, content))
                : PromptChanges.ForNew(content, renderer, validator);
            var duplicate = await FindDuplicateAsync(content, query.CardId, cancellationToken);

            return changes.OnSuccess(value => Describe(value, duplicate));
        });

    private static CardPreview Describe(PromptChanges changes, Guid? duplicateOf)
    {
        IEnumerable<PromptPreview> prompts =
        [
            .. Describe(changes.Reset, PromptPreview.Reset),
            .. Describe(changes.Unchanged, PromptPreview.Unchanged),
            .. Describe(changes.Created, PromptPreview.Created),
        ];

        return new CardPreview([.. prompts.OrderBy(prompt => prompt.Ordinal)], [.. changes.Removed.Select(ordinal => ordinal.Value)], duplicateOf);
    }

    private static IEnumerable<PromptPreview> Describe(IEnumerable<RenderedPrompt> prompts, string change) =>
        prompts.Select(prompt => new PromptPreview(prompt.Ordinal.Value, prompt.Content.Question.Value, prompt.Content.Answer.Value, change));

    private Result<PromptChanges> Compare(Card card, CardContent content) =>
        CardContent.Create(card.Type, card.Fields).OnSuccess(current => PromptChanges.Between(current, content, renderer, validator));

    private async Task<Guid?> FindDuplicateAsync(CardContent content, Guid? cardId, CancellationToken cancellationToken)
    {
        var hash = content.Fields.HashFirstField(content.Type);
        var matches = await db.Cards
            .Where(card => card.Type == content.Type && card.FirstFieldHash == hash)
            .OrderBy(card => card.CreatedAt)
            .Select(card => card.Id)
            .Take(2)
            .ToListAsync(cancellationToken);

        return matches.FirstOrDefault(id => id.Value != cardId)?.Value;
    }
}
