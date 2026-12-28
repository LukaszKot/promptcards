using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Domain.Aggregates;

public sealed class Deck : AggregateRoot<DeckId>
{
    public const string DefaultName = "Default";

    private Deck(DeckId id, UserId userId, DeckId? parentId, string name, PresetId presetId, bool isDefault, DateTimeOffset createdAt)
        : base(id)
    {
        UserId = userId;
        ParentId = parentId;
        Name = name;
        PresetId = presetId;
        IsDefault = isDefault;
        CreatedAt = createdAt;
    }

    public UserId UserId { get; private set; }

    public DeckId? ParentId { get; private set; }

    public string Name { get; private set; }

    public string? Description { get; private set; }

    public PresetId PresetId { get; private set; }

    public bool IsDefault { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static Deck CreateDefault(UserId userId, Preset preset, DateTimeOffset now) =>
        new(DeckId.New(), userId, null, DefaultName, preset.Id, true, now);

    public static Deck Create(UserId userId, DeckId? parentId, string name, PresetId presetId, DateTimeOffset now) =>
        new(DeckId.New(), userId, parentId, name, presetId, false, now);
}
