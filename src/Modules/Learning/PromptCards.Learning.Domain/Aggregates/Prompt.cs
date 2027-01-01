using PromptCards.Learning.Domain.Entities;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Scheduling;
using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Results;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Domain.Aggregates;

public sealed class Prompt : AggregateRoot<PromptId>
{
    private Prompt(PromptId id, CardId cardId, UserId userId, PromptOrdinal ordinal)
        : base(id)
    {
        CardId = cardId;
        UserId = userId;
        Ordinal = ordinal;
    }

    public CardId CardId { get; private set; }

    public Card Card { get; private set; } = null!;

    public UserId UserId { get; private set; }

    public PromptOrdinal Ordinal { get; private set; }

    public ContentVersion ContentVersion { get; private set; } = ContentVersion.First;

    public PromptContent Content { get; private set; } = null!;

    public PromptSchedule Schedule { get; private set; } = null!;

    public PromptOverrides Overrides { get; private set; } = PromptOverrides.None;

    public static Result<Prompt> Create(Card card, PromptOrdinal ordinal, PromptContent content, NewPosition newPosition) =>
        PromptSchedule.From(PromptState.New, newPosition)
            .OnSuccess(schedule => new Prompt(PromptId.New(), card.Id, card.UserId, ordinal) { Content = content, Schedule = schedule });

    public Result Reschedule(PromptState state) =>
        PromptSchedule.From(state, Schedule.NewPosition).OnSuccess(schedule => { Schedule = schedule; });

    public Result<ReviewEvent> Reset(PromptContent content, NewPosition position, DateTimeOffset now)
    {
        var before = TakeSnapshot();

        return PromptSchedule.From(PromptState.New, position).OnSuccess(schedule =>
        {
            ContentVersion = ContentVersion.Next();
            Content = content;
            Schedule = schedule;

            var reset = new ReviewEvent(ReviewEventId.New())
            {
                UserId = UserId,
                PromptId = Id,
                ContentVersion = ContentVersion,
                Kind = ReviewKind.Reset,
                Reason = ReviewReason.ContentEdit,
                AnsweredAt = now,
                ReceivedAt = now,
            };
            reset.SetStates(before, TakeSnapshot());

            return reset;
        });
    }

    public Result<ReviewEvent> Answer(Answer answer, IReadOnlyList<ReviewEvent> later, ReplayRules rules, bool hasLeechTag)
    {
        var before = later.Count > 0 ? later[0].StateBefore! : TakeSnapshot();

        return rules.Answer(Id, before, answer.Rating, answer.AnsweredAt).OnSuccess(answered => later
            .Aggregate((Result<Replayed>)answered, (previous, next) => previous.OnSuccess(state => next.Replay(state, rules)))
            .OnSuccess(latest =>
            {
                Restore(latest.State);
                var recorded = Record(answer, KindOf(before), latest.IsNewLeech && !hasLeechTag ? ReviewReason.Leech : null);
                recorded.SetStates(before, answered.State);

                return recorded;
            }));
    }

    public ReviewEvent RecordStale(Answer answer) => Record(answer, ReviewKind.Stale, null);

    public void Undo(ReviewEvent answer) => Restore(answer.StateBefore!);

    public void Refresh(PromptContent content) => Content = content;

    public PromptSnapshot TakeSnapshot() => new() { Schedule = Schedule, Overrides = Overrides };

    private static ReviewKind KindOf(PromptSnapshot before) => before.Schedule.State switch
    {
        PromptPhase.Review => ReviewKind.Review,
        PromptPhase.Relearning => ReviewKind.Relearn,
        _ => ReviewKind.Learn,
    };

    private void Restore(PromptSnapshot state)
    {
        Schedule = state.Schedule;
        Overrides = state.Overrides;
    }

    private ReviewEvent Record(Answer answer, ReviewKind kind, ReviewReason? reason) => new(ReviewEventId.New())
    {
        UserId = UserId,
        PromptId = Id,
        ContentVersion = answer.ContentVersion,
        Kind = kind,
        Reason = reason,
        Rating = answer.Rating,
        AnsweredAt = answer.AnsweredAt,
        ReceivedAt = answer.ReceivedAt,
        Duration = answer.Duration,
        DeviceId = answer.DeviceId,
        ClientEventId = answer.ClientEventId,
    };
}
