using Mediator;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Media.Contracts;

public sealed record UploadMediaCommand(Stream Content) : ICommand<Result<UploadedMedia>>;
