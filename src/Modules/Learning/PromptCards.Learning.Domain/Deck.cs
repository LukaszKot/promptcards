using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Domain;

public sealed class Deck : AggregateRoot<Guid>
{
    public const string DefaultName = "Default";

    private Deck(Guid id, UserId userId, string name, Guid presetId)
        : base(id)
    {
        UserId = userId;
        Name = name;
        PresetId = presetId;
    }

    public UserId UserId { get; private set; }

    public string Name { get; private set; }

    public Guid PresetId { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static Deck CreateDefault(UserId userId, Preset preset) => new(Guid.CreateVersion7(), userId, DefaultName, preset.Id);
}
