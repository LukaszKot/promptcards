using Mediator;

using PromptCards.Learning.Contracts;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Application.Queries;

public sealed class GetStudyPackHandler : IQueryHandler<GetStudyPackQuery, Result<StudyPackDownload>>
{
    public ValueTask<Result<StudyPackDownload>> Handle(GetStudyPackQuery query, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
