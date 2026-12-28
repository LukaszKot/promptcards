using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record ReviewEventId
{
    public static readonly Error Empty = new("review-event.empty-id", "A review event ID can't be empty.");

    private ReviewEventId(Guid value) => Value = value;

    public Guid Value { get; }

    public static ReviewEventId New() => new(Guid.CreateVersion7());

    public static Result<ReviewEventId> Create(Guid value) => value == Guid.Empty ? Empty : new ReviewEventId(value);

    public override string ToString() => Value.ToString();
}
