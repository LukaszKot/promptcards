using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Domain.Entities;

public sealed class AuditEntry(AuditEntryId id) : Entity<AuditEntryId>(id)
{
    public required UserId UserId { get; init; }

    public required AuditActorType ActorType { get; init; }

    public ActorId? ActorId { get; init; }

    public ActorName? ActorName { get; init; }

    public required AuditAction Action { get; init; }

    public required AuditedEntityType EntityType { get; init; }

    public required AuditedEntityId EntityId { get; init; }

    public string? DiffJson { get; init; }

    public required DateTimeOffset At { get; init; }
}
