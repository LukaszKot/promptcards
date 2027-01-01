using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record AnswerDuration
{
    public const int MaxMilliseconds = 60_000;

    public static readonly Error NegativeError = new("review.negative-duration", "An answer can't take less than 0 milliseconds.");

    private AnswerDuration(int milliseconds) => Milliseconds = milliseconds;

    public int Milliseconds { get; private init; }

    public static Result<AnswerDuration> Create(int milliseconds) =>
        milliseconds >= 0 ? new AnswerDuration(Math.Min(milliseconds, MaxMilliseconds)) : NegativeError;
}
