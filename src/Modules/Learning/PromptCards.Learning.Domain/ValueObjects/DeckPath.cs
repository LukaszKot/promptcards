using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record DeckPath
{
    private DeckPath(IReadOnlyList<DeckName> names) => Names = names;

    public IReadOnlyList<DeckName> Names { get; }

    public static Result<DeckPath> Create(string? value)
    {
        var names = (value ?? "").Split(DeckName.Separator).Select(DeckName.Create).ToArray();

        return Result.Combine(names).OnSuccess(() => new DeckPath([.. names.Select(name => name.Value)]));
    }

    public override string ToString() => string.Join(DeckName.Separator, Names);
}
