using Mediator;

using PromptCards.Learning.Contracts;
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
                ? (await db.FindCardAsync(id, cancellationToken)).OnSuccess(card => card.CompareWith(content, renderer, validator))
                : PromptChanges.ForNew(content, renderer, validator);
            var duplicate = await db.FindDuplicateAsync(content, query.CardId, cancellationToken);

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
}
