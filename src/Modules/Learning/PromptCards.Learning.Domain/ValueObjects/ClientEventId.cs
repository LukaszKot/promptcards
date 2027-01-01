using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record ClientEventId
{
    public static readonly Error EmptyError = new("client-event.empty-id", "A client event ID can't be empty.");

    private ClientEventId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<ClientEventId> Create(Guid value) => value == Guid.Empty ? EmptyError : new ClientEventId(value);

    public override string ToString() => Value.ToString();
}
