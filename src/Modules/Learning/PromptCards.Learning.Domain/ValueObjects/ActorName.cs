using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record ActorName
{
    public const int MaxLength = 256;

    public static readonly Error EmptyError = new("actor.empty-name", "An actor name can't be empty.");

    public static readonly Error TooLongError = new("actor.name-too-long", $"An actor name can't be longer than {MaxLength} characters.");

    private ActorName(string value) => Value = value;

    public string Value { get; }

    public static Result<ActorName> Create(string? value) =>
        string.IsNullOrWhiteSpace(value) ? EmptyError
        : value.Length > MaxLength ? TooLongError
        : new ActorName(value);

    public override string ToString() => Value;
}
