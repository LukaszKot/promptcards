using Mediator;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Contracts;

public sealed record ChangePromptsCommand(
    string? Action,
    IReadOnlyList<Guid>? PromptIds = null,
    IReadOnlyList<Guid>? CardIds = null,
    string? Due = null,
    string? Position = null,
    int? Flag = null) : ICommand<Result<ChangePromptsResult>>;
