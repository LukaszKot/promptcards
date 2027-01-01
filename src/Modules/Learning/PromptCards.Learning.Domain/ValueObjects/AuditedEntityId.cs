using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record AuditedEntityId
{
    public static readonly Error EmptyError = new("audited-entity.empty-id", "An audited entity ID can't be empty.");

    private AuditedEntityId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<AuditedEntityId> Create(Guid value) => value == Guid.Empty ? EmptyError : new AuditedEntityId(value);

    public override string ToString() => Value.ToString();
}
