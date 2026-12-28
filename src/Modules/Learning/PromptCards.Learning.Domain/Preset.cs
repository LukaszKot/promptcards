using PromptCards.Scheduling;
using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Domain;

public sealed class Preset : AggregateRoot<PresetId>
{
    public const string DefaultName = "Default";
    public const double DefaultDesiredRetention = 0.9;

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

    public IReadOnlyList<double> FsrsParams { get; private set; } = Fsrs6.DefaultParameters;

    public double DesiredRetention { get; private set; } = DefaultDesiredRetention;

    public static Preset CreateDefault(UserId userId) => new(PresetId.New(), userId, DefaultName, true);
}
