using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Application;

internal static class PresetQueries
{
    public static readonly Error NotFoundError = new("preset.not-found", "The preset doesn't exist.", ErrorType.NotFound);

    public static Task<Result<Preset>> FindPresetAsync(this ILearningDbContext db, Guid id, CancellationToken cancellationToken) =>
        PresetId.Create(id).OnSuccessAsync(async Task<Result<Preset>> (presetId) =>
            await db.Presets.SingleOrDefaultAsync(preset => preset.Id == presetId, cancellationToken) is { } preset ? preset : NotFoundError);
}
