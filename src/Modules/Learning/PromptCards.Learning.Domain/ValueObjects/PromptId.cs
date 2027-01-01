using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record PromptId
{
    public static readonly Error EmptyError = new("prompt.empty-id", "A prompt ID can't be empty.");

    private PromptId(Guid value) => Value = value;

    public Guid Value { get; }

    public static PromptId New() => new(Guid.CreateVersion7());

    public static Result<PromptId> Create(Guid value) => value == Guid.Empty ? EmptyError : new PromptId(value);

    public override string ToString() => Value.ToString();
}
