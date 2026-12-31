using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record AuditedEntityType
{
    public const int MaxLength = 50;

    public static readonly AuditedEntityType Card = new("card");

    public static readonly Error Empty = new("audit.empty-entity-type", "An audited entity type can't be empty.");

    public static readonly Error TooLong = new("audit.entity-type-too-long", $"An audited entity type can't be longer than {MaxLength} characters.");

    private AuditedEntityType(string value) => Value = value;

    public string Value { get; }

    public static Result<AuditedEntityType> Create(string? value) =>
        string.IsNullOrWhiteSpace(value) ? Empty
        : value.Length > MaxLength ? TooLong
        : new AuditedEntityType(value);

    public override string ToString() => Value;
}
