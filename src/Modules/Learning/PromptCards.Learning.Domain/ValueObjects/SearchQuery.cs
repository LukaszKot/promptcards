using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public static class SearchQuery
{
    public const string InvalidCode = "search.invalid-query";

    public static readonly Error TooLongError = new("search.query-too-long", "");

    public static Result<SearchFilter> Parse(string? text) => new SearchFilter.Any([]);
}
