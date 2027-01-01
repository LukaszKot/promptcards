using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record ActorId
{
    public const int MaxLength = 512;

    public static readonly Error EmptyError = new("actor.empty-id", "An actor ID can't be empty.");

    public static readonly Error TooLongError = new("actor.id-too-long", $"An actor ID can't be longer than {MaxLength} characters.");

    private ActorId(string value) => Value = value;

    public string Value { get; }

    public static Result<ActorId> Create(string? value) =>
        string.IsNullOrWhiteSpace(value) ? EmptyError
        : value.Length > MaxLength ? TooLongError
        : new ActorId(value);

    public override string ToString() => Value;
}
