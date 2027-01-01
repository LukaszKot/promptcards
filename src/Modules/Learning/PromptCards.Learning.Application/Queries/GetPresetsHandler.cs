using Mediator;

using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.Aggregates;

namespace PromptCards.Learning.Application.Queries;

public sealed class GetPresetsHandler(ILearningDbContext db) : IQueryHandler<GetPresetsQuery, PresetsResult>
{
    public async ValueTask<PresetsResult> Handle(GetPresetsQuery query, CancellationToken cancellationToken)
    {
        var presets = await db.Presets.AsNoTracking()
            .OrderByDescending(preset => preset.IsDefault)
            .ThenBy(preset => preset.Name)
            .ThenBy(preset => preset.Id)
            .ToListAsync(cancellationToken);

        return new PresetsResult([.. presets.Select(Describe)]);
    }

    private static PresetDetails Describe(Preset preset) => new(
        preset.Id.Value,
        preset.Name.Value,
        preset.IsDefault,
        new PresetOptionValues(
            preset.Options.NewPerDay.Value,
            preset.Options.ReviewsPerDay.Value,
            preset.Options.NewIgnoresReviewLimit,
            preset.Options.LearningSteps.ToString(),
            preset.Options.RelearningSteps.ToString(),
            preset.DesiredRetention.Value,
            preset.Options.MaximumInterval.Value,
            preset.Options.LeechThreshold.Value,
            WireName.Of(preset.Options.LeechAction),
            preset.Options.BuryNew,
            preset.Options.BuryReviews,
            preset.Options.BuryInterdayLearning,
            WireName.Of(preset.Options.NewMix),
            WireName.Of(preset.Options.InterdayLearningMix),
            preset.FsrsParams.Values));
}
