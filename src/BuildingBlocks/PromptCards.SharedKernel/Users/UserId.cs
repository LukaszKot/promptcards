namespace PromptCards.SharedKernel.Users;

public sealed record UserId(Guid Value)
{
    public Guid Value { get; } = Value != Guid.Empty
        ? Value
        : throw new ArgumentException("A user ID can't be empty.", nameof(Value));

    public override string ToString() => Value.ToString();
}
