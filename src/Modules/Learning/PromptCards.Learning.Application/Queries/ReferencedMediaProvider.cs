using System.Text.RegularExpressions;

using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Contracts;

namespace PromptCards.Learning.Application.Queries;

public sealed partial class ReferencedMediaProvider(ILearningDbContext db) : IReferencedMediaProvider
{
    private const string Scheme = "media:";

    public async Task<IReadOnlySet<Guid>> GetIdsAsync(CancellationToken cancellationToken)
    {
        var html = db.Prompts.IgnoreQueryFilters(["SoftDelete"])
            .Where(prompt => prompt.Content.Question.Value.Contains(Scheme) || prompt.Content.Answer.Value.Contains(Scheme))
            .Select(prompt => prompt.Content.Question.Value + prompt.Content.Answer.Value)
            .AsAsyncEnumerable();

        return await html
            .SelectMany(text => MediaReference().Matches(text).Select(match => Guid.Parse(match.Groups[1].ValueSpan)))
            .ToHashSetAsync(cancellationToken: cancellationToken);
    }

    [GeneratedRegex(Scheme + "([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MediaReference();
}
