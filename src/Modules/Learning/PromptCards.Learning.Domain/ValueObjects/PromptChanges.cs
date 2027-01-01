using PromptCards.Learning.Domain.Services;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record PromptChanges
{
    public IReadOnlyList<RenderedPrompt> Reset { get; private init; } = [];

    public IReadOnlyList<RenderedPrompt> Unchanged { get; private init; } = [];

    public IReadOnlyList<RenderedPrompt> Created { get; private init; } = [];

    public IReadOnlyList<PromptOrdinal> Removed { get; private init; } = [];

    public static Result<PromptChanges> ForNew(CardContent content, IMarkdownRenderer renderer, IHtmlValidator validator) =>
        content.Render(renderer, validator).OnSuccess(prompts => new PromptChanges { Created = prompts });

    public static Result<PromptChanges> Between(CardContent before, CardContent after, IMarkdownRenderer renderer, IHtmlValidator validator)
    {
        var old = before.Render(renderer, validator);
        var current = after.Render(renderer, validator);

        return Result.Combine(old, current).OnSuccess(() => Compare(old.Value, current.Value));
    }

    public bool FitStoredPrompts(IEnumerable<PromptOrdinal> stored) =>
        Reset.Concat(Unchanged).Select(prompt => prompt.Ordinal).Concat(Removed).ToHashSet().SetEquals(stored);

    private static PromptChanges Compare(IReadOnlyList<RenderedPrompt> before, IReadOnlyList<RenderedPrompt> after)
    {
        var hashes = before.ToDictionary(prompt => prompt.Ordinal, prompt => prompt.Content.Hash());
        var kept = after.Where(prompt => hashes.ContainsKey(prompt.Ordinal)).ToLookup(prompt => prompt.Content.Hash() == hashes[prompt.Ordinal]);

        return new PromptChanges
        {
            Reset = [.. kept[false]],
            Unchanged = [.. kept[true]],
            Created = [.. after.Where(prompt => !hashes.ContainsKey(prompt.Ordinal))],
            Removed = [.. hashes.Keys.Except(after.Select(prompt => prompt.Ordinal))],
        };
    }
}
