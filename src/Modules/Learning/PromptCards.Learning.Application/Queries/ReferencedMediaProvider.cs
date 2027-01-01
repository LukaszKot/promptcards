using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Contracts;

namespace PromptCards.Learning.Application.Queries;

public sealed class ReferencedMediaProvider(ILearningDbContext db) : IReferencedMediaProvider
{
    public async Task<IReadOnlySet<Guid>> GetIdsAsync(CancellationToken cancellationToken)
    {
        var html = db.Prompts.IgnoreQueryFilters(["SoftDelete"])
            .Where(prompt => prompt.Content.Question.Value.Contains(MediaReferences.Scheme) || prompt.Content.Answer.Value.Contains(MediaReferences.Scheme))
            .Select(prompt => prompt.Content.Question.Value + prompt.Content.Answer.Value)
            .AsAsyncEnumerable();

        return await html
            .SelectMany(MediaReferences.FindIds)
            .ToHashSetAsync(cancellationToken: cancellationToken);
    }
}
