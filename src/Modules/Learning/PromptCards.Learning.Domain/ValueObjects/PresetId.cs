using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record PresetId
{
    public static readonly Error EmptyError = new("preset.empty-id", "A preset ID can't be empty.");

    private PresetId(Guid value) => Value = value;

    public Guid Value { get; }

    public static PresetId New() => new(Guid.CreateVersion7());

    public static Result<PresetId> Create(Guid value) => value == Guid.Empty ? EmptyError : new PresetId(value);

    public override string ToString() => Value.ToString();
}
