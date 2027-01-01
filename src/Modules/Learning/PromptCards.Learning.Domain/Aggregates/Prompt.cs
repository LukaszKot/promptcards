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
            .Aggregate(
                (Result<List<Replayed>>)new List<Replayed> { answered },
                (replayed, next) => replayed.OnSuccess(steps => next.Replay(steps[^1], rules).OnSuccess(step => steps.Append(step).ToList())))
            .OnSuccess(steps =>
            {
                later.Index().ToList().ForEach(next => next.Item.SetStates(steps[next.Index].State, steps[next.Index + 1].State));
                var latest = steps[^1];
                Restore(latest.State);
                var recorded = Record(answer, KindOf(before), latest.IsNewLeech && !hasLeechTag ? ReviewReason.Leech : null);
                recorded.SetStates(before, answered.State);

                return recorded;
            }));
    }

    public ReviewEvent RecordStale(Answer answer) => Record(answer, ReviewKind.Stale, null);

    public void Undo(ReviewEvent answer) => Restore(answer.StateBefore!);

    public ReviewEvent Suspend(DateTimeOffset now) => Change(Overrides with { Suspended = true }, now);

    public ReviewEvent Unsuspend(DateTimeOffset now) => Change(Overrides with { Suspended = false }, now);

    public ReviewEvent Bury(DateTimeOffset until, DateTimeOffset now) => Change(Overrides with { BuriedUntil = until }, now);

    public ReviewEvent Unbury(DateTimeOffset now) => Change(Overrides with { BuriedUntil = null }, now);

    public ReviewEvent SetFlag(PromptFlag flag, DateTimeOffset now) => Change(Overrides with { Flag = flag }, now);

    public Result<ReviewEvent> Forget(NewPosition position, DateTimeOffset now) => Change(PromptState.New, position, now);

    public Result<ReviewEvent> Reposition(NewPosition position, DateTimeOffset now) => Change(Schedule.ToPromptState(), position, now);

    public Result<ReviewEvent> SetDue(int days, StudyCalendar calendar, DateTimeOffset now)
    {
        var state = Schedule.ToPromptState();

        return Change(
            state with
            {
                State = PromptPhase.Review,
                Step = null,
                DueAt = calendar.DayStart(calendar.StudyDay(now).AddDays(days)),
                ScheduledDays = state.State == PromptPhase.Review ? state.ScheduledDays : Math.Max(days, 1),
                Memory = state.Memory ?? Fsrs6.InitialState(Rating.Good),
                LastReviewedAt = state.LastReviewedAt ?? now,
            },
            null,
            now);
    }

    public void Refresh(PromptContent content) => Content = content;

    public PromptSnapshot TakeSnapshot() => new() { Schedule = Schedule, Overrides = Overrides };

    private static ReviewKind KindOf(PromptSnapshot before) => before.Schedule.State switch
    {
        PromptPhase.Review => ReviewKind.Review,
        PromptPhase.Relearning => ReviewKind.Relearn,
        _ => ReviewKind.Learn,
    };

    private Result<ReviewEvent> Change(PromptState state, NewPosition? position, DateTimeOffset now) =>
        PromptSchedule.From(state, position).OnSuccess(schedule => Change(new PromptSnapshot { Schedule = schedule, Overrides = Overrides }, now));

    private ReviewEvent Change(PromptOverrides overrides, DateTimeOffset now) =>
        Change(new PromptSnapshot { Schedule = Schedule, Overrides = overrides }, now);

    private ReviewEvent Change(PromptSnapshot after, DateTimeOffset now)
    {
        var manual = new ReviewEvent(ReviewEventId.New())
        {
            UserId = UserId,
            PromptId = Id,
            ContentVersion = ContentVersion,
            Kind = ReviewKind.Manual,
            AnsweredAt = now,
            ReceivedAt = now,
        };
        manual.SetStates(TakeSnapshot(), after);
        Restore(after);

        return manual;
    }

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
