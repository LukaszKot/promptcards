using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Scheduling;
using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Domain.Aggregates;

public sealed class Prompt : AggregateRoot<PromptId>
{
    private Prompt(PromptId id, CardId cardId, UserId userId, int ordinal, string questionHtml, string answerHtml, int? newPosition)
        : base(id)
    {
        CardId = cardId;
        UserId = userId;
        Ordinal = ordinal;
        QuestionHtml = questionHtml;
        AnswerHtml = answerHtml;
        NewPosition = newPosition;
    }

    public CardId CardId { get; private set; }

    public Card Card { get; private set; } = null!;

    public UserId UserId { get; private set; }

    public int Ordinal { get; private set; }

    public int ContentVersion { get; private set; } = 1;

    public string QuestionHtml { get; private set; }

    public string AnswerHtml { get; private set; }

    public PromptPhase State { get; private set; }

    public int? Step { get; private set; }

    public DateTimeOffset? DueAt { get; private set; }

    public int ScheduledDays { get; private set; }

    public double? Stability { get; private set; }

    public double? Difficulty { get; private set; }

    public DateTimeOffset? LastReviewedAt { get; private set; }

    public int Reps { get; private set; }

    public int Lapses { get; private set; }

    public int? NewPosition { get; private set; }

    public bool Suspended { get; private set; }

    public DateTimeOffset? BuriedUntil { get; private set; }

    public int Flag { get; private set; }

    public static Prompt Create(Card card, int ordinal, string questionHtml, string answerHtml, int newPosition) =>
        new(PromptId.New(), card.Id, card.UserId, ordinal, questionHtml, answerHtml, newPosition);

    public PromptState ToPromptState() => new(
        State,
        Step,
        DueAt,
        ScheduledDays,
        Stability is { } stability && Difficulty is { } difficulty ? new MemoryState(stability, difficulty) : null,
        LastReviewedAt,
        Reps,
        Lapses);

    public void Schedule(PromptState state)
    {
        State = state.State;
        Step = state.Step;
        DueAt = state.DueAt;
        ScheduledDays = state.ScheduledDays;
        Stability = state.Memory?.Stability;
        Difficulty = state.Memory?.Difficulty;
        LastReviewedAt = state.LastReviewedAt;
        Reps = state.Reps;
        Lapses = state.Lapses;
        NewPosition = state.State == PromptPhase.New ? NewPosition : null;
    }

    public PromptSnapshot TakeSnapshot() => new()
    {
        State = State,
        Step = Step,
        DueAt = DueAt,
        ScheduledDays = ScheduledDays,
        Stability = Stability,
        Difficulty = Difficulty,
        LastReviewedAt = LastReviewedAt,
        Reps = Reps,
        Lapses = Lapses,
        NewPosition = NewPosition,
        Suspended = Suspended,
        BuriedUntil = BuriedUntil,
        Flag = Flag,
    };
}
