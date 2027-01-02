namespace PromptCards.Learning.Application.Search;

internal sealed record SearchPage(IReadOnlyList<Guid> Ids, SearchCursor? Next);
