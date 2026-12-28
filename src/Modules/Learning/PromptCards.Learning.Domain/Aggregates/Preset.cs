using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Domain.Aggregates;

public sealed class Preset : AggregateRoot<PresetId>
{
    public const string DefaultName = "Default";

    private Preset(PresetId id, UserId userId, string name, bool isDefault)
        : base(id)
    {
        UserId = userId;
        Name = name;
        IsDefault = isDefault;
    }

    public UserId UserId { get; private set; }

    public string Name { get; private set; }

    public bool IsDefault { get; private set; }

    public PresetOptions Options { get; private set; } = PresetOptions.CreateDefault();

    public FsrsParameters FsrsParams { get; private set; } = FsrsParameters.Default;

    public DesiredRetention DesiredRetention { get; private set; } = DesiredRetention.Default;

    public static Preset CreateDefault(UserId userId) => new(PresetId.New(), userId, DefaultName, true);
}
