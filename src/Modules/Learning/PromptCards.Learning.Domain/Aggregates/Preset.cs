using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Scheduling;
using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Results;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Domain.Aggregates;

public sealed class Preset : AggregateRoot<PresetId>
{
    public static readonly Error DefaultError = new("preset.default", "The Default preset can't be deleted.");

    private Preset(PresetId id, UserId userId, PresetName name, bool isDefault)
        : base(id)
    {
        UserId = userId;
        Name = name;
        IsDefault = isDefault;
    }

    public UserId UserId { get; private set; }

    public PresetName Name { get; private set; }

    public bool IsDefault { get; private set; }

    public PresetOptions Options { get; private set; } = PresetOptions.CreateDefault();

    public FsrsParameters FsrsParams { get; private set; } = FsrsParameters.Default;

    public DesiredRetention DesiredRetention { get; private set; } = DesiredRetention.Default;

    public static Preset CreateDefault(UserId userId) => new(PresetId.New(), userId, PresetName.Default, true);

    public static Preset Create(UserId userId, PresetName name) => new(PresetId.New(), userId, name, false);

    public void Change(PresetName name, PresetOptions options, FsrsParameters fsrsParams, DesiredRetention desiredRetention)
    {
        Name = name;
        Options = options;
        FsrsParams = fsrsParams;
        DesiredRetention = desiredRetention;
    }

    public SchedulingOptions ToSchedulingOptions() => new()
    {
        LearningSteps = Options.LearningSteps.Values,
        RelearningSteps = Options.RelearningSteps.Values,
        DesiredRetention = DesiredRetention.Value,
        MaximumInterval = Options.MaximumInterval.Value,
        LeechThreshold = Options.LeechThreshold.Value,
    };

    public Result CheckDeletable() => IsDefault ? Result.Failure(DefaultError) : Result.Success();
}
