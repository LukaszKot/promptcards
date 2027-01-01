using Mediator;

namespace PromptCards.Learning.Contracts;

public sealed record AnswerPromptCommand(
    Guid ClientEventId,
    Guid PromptId,
    int ContentVersion,
    string? Rating,
    DateTimeOffset AnsweredAt,
    int DurationMs,
    string? DeviceId) : ICommand<AnswerPromptResult>;
