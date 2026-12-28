using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Scheduling;
using PromptCards.SharedKernel.Domain;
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

    public static Prompt Create(Card card, PromptOrdinal ordinal, PromptContent content, NewPosition newPosition) =>
        new(PromptId.New(), card.Id, card.UserId, ordinal)
        {
            Content = content,
            Schedule = PromptSchedule.From(PromptState.New, newPosition),
        };

    public void Reschedule(PromptState state) => Schedule = PromptSchedule.From(state, Schedule.NewPosition);

    public PromptSnapshot TakeSnapshot() => new() { Schedule = Schedule, Overrides = Overrides };
}
