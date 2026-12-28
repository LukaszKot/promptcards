using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Domain;

public sealed class Deck : AggregateRoot<DeckId>
{
    public const string DefaultName = "Default";

    private Deck(DeckId id, UserId userId, string name, PresetId presetId)
        : base(id)
    {
        UserId = userId;
        Name = name;
        PresetId = presetId;
    }

    public UserId UserId { get; private set; }

    public string Name { get; private set; }

    public PresetId PresetId { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static Deck CreateDefault(UserId userId, Preset preset) => new(DeckId.New(), userId, DefaultName, preset.Id);
}
