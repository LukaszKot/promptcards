using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Domain;

public sealed class Preset : AggregateRoot<PresetId>
{
    public const string DefaultName = "Default";

    private Preset(PresetId id, UserId userId, string name)
        : base(id)
    {
        UserId = userId;
        Name = name;
    }

    public UserId UserId { get; private set; }

    public string Name { get; private set; }

    public static Preset CreateDefault(UserId userId) => new(PresetId.New(), userId, DefaultName);
}
