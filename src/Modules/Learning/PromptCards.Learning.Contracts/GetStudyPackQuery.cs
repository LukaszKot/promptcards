using Mediator;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Contracts;

public sealed record GetStudyPackQuery(Guid DeckId, int Days) : IQuery<Result<StudyPackDownload>>;
