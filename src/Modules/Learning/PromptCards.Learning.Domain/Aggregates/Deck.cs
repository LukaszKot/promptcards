using PromptCards.Learning.Domain.Events;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Results;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Domain.Aggregates;

public sealed class Deck : AggregateRoot<DeckId>
{
    public static readonly Error UnknownError = new("deck.unknown", "The deck doesn't exist or is in Trash.");

    public static readonly Error DefaultError = new("deck.default", "The Default deck and the decks that contain it can't be deleted.");

    public static readonly Error CycleError = new("deck.cycle", "A deck can't be moved into itself or its subdecks.");

    public static readonly Error NameTakenError = new(
        "deck.name-taken", "Another deck in the same place already has this name.", ErrorType.Conflict);

    private Deck(DeckId id, UserId userId, DeckId? parentId, DeckName name, PresetId presetId, bool isDefault, DateTimeOffset createdAt)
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

    public DeckName Name { get; private set; }

    public string? Description { get; private set; }

    public PresetId PresetId { get; private set; }

    public bool IsDefault { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static Deck CreateDefault(UserId userId, Preset preset, DateTimeOffset now) =>
        new(DeckId.New(), userId, null, DeckName.Default, preset.Id, true, now);

    public static Deck Create(
        UserId userId, DeckId? parentId, DeckName name, PresetId presetId, string? description, DateTimeOffset now)
    {
        var deck = new Deck(DeckId.New(), userId, parentId, name, presetId, false, now) { Description = NullIfBlank(description) };
        deck.Raise(new DeckCreated(deck.Id, userId, deck.TakeSnapshot(), now));

        return deck;
    }

    public DeckSnapshot TakeSnapshot() => new(ParentId, Name, Description, PresetId);

    public void Update(DeckSnapshot changed, DateTimeOffset now)
    {
        var before = TakeSnapshot();
        (ParentId, Name, Description, PresetId) = changed with { Description = NullIfBlank(changed.Description) };
        if (TakeSnapshot() != before)
        {
            Raise(new DeckUpdated(Id, UserId, before, TakeSnapshot(), now));
        }
    }

    public void Delete(int cards, DateTimeOffset now)
    {
        DeletedAt = now;
        Raise(new DeckDeleted(Id, UserId, TakeSnapshot(), cards, now));
    }

    private static string? NullIfBlank(string? description) => string.IsNullOrWhiteSpace(description) ? null : description;
}
