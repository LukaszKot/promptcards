using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record AuditAction
{
    public const int MaxLength = 50;

    public static readonly AuditAction Created = new("create");

    public static readonly AuditAction Updated = new("update");

    public static readonly AuditAction Deleted = new("delete");

    public static readonly Error EmptyError = new("audit.empty-action", "An audit action can't be empty.");

    public static readonly Error TooLongError = new("audit.action-too-long", $"An audit action can't be longer than {MaxLength} characters.");

    private AuditAction(string value) => Value = value;

    public string Value { get; }

    public static Result<AuditAction> Create(string? value) =>
        string.IsNullOrWhiteSpace(value) ? EmptyError
        : value.Length > MaxLength ? TooLongError
        : new AuditAction(value);

    public override string ToString() => Value;
}
