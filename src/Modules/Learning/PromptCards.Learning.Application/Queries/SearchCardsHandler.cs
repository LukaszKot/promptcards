using Mediator;

using PromptCards.Learning.Contracts;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Application.Queries;

public sealed class SearchCardsHandler : IQueryHandler<SearchCardsQuery, Result<SearchCardsResult>>
{
    public ValueTask<Result<SearchCardsResult>> Handle(SearchCardsQuery query, CancellationToken cancellationToken) =>
        ValueTask.FromResult<Result<SearchCardsResult>>(new SearchCardsResult([], null));
}
