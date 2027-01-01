using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record AuditEntryId
{
    public static readonly Error EmptyError = new("audit-entry.empty-id", "An audit entry ID can't be empty.");

    private AuditEntryId(Guid value) => Value = value;

    public Guid Value { get; }

    public static AuditEntryId New() => new(Guid.CreateVersion7());

    public static Result<AuditEntryId> Create(Guid value) => value == Guid.Empty ? EmptyError : new AuditEntryId(value);

    public override string ToString() => Value.ToString();
}
