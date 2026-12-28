using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Scheduling;
using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Domain.Entities;

public sealed class ReviewEvent(ReviewEventId id) : Entity<ReviewEventId>(id)
{
    public required UserId UserId { get; init; }

    public required PromptId PromptId { get; init; }

    public required int ContentVersion { get; init; }

    public required ReviewKind Kind { get; init; }

    public string? Reason { get; init; }

    public Rating? Rating { get; init; }

    public required DateTimeOffset AnsweredAt { get; init; }

    public required DateTimeOffset ReceivedAt { get; init; }

    public int? DurationMs { get; init; }

    public string? DeviceId { get; init; }

    public ClientEventId? ClientEventId { get; init; }

    public PromptSnapshot? StateBefore { get; private set; }

    public PromptSnapshot? StateAfter { get; private set; }

    public void SetStates(PromptSnapshot before, PromptSnapshot after)
    {
        StateBefore = before;
        StateAfter = after;
    }
}
