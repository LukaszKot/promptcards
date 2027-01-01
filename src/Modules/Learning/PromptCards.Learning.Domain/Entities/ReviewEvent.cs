using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Scheduling;
using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Results;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Domain.Entities;

public sealed class ReviewEvent(ReviewEventId id) : Entity<ReviewEventId>(id)
{
    public required UserId UserId { get; init; }

    public required PromptId PromptId { get; init; }

    public required ContentVersion ContentVersion { get; init; }

    public required ReviewKind Kind { get; init; }

    public ReviewReason? Reason { get; init; }

    public Rating? Rating { get; init; }

    public required DateTimeOffset AnsweredAt { get; init; }

    public required DateTimeOffset ReceivedAt { get; init; }

    public AnswerDuration? Duration { get; init; }

    public DeviceId? DeviceId { get; init; }

    public ClientEventId? ClientEventId { get; init; }

    public PromptSnapshot? StateBefore { get; private set; }

    public PromptSnapshot? StateAfter { get; private set; }

    public void SetStates(PromptSnapshot before, PromptSnapshot after)
    {
        StateBefore = before;
        StateAfter = after;
    }

    public Result<Replayed> Replay(Replayed previous, ReplayRules rules)
    {
        var (before, after) = (StateBefore!, StateAfter!);
        var replayed = Rating is { } rating
            ? rules.Answer(PromptId, previous.State, rating, AnsweredAt)
            : new Replayed(previous.State.Repeat(before, after), false);

        return replayed.OnSuccess(current =>
        {
            SetStates(previous.State, current.State);

            return current with { IsNewLeech = previous.IsNewLeech || (current.IsNewLeech && !rules.WasLeech(before, after)) };
        });
    }
}
