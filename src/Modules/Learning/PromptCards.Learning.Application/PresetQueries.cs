using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Application;

internal static class PresetQueries
{
    public static readonly Error NotFoundError = new("preset.not-found", "The preset doesn't exist.", ErrorType.NotFound);

    public static readonly Error UnknownError = new("preset.unknown", "The preset doesn't exist.");

    public static readonly Error MissingDefaultError = new(
        "preset.default-missing", "The Default preset is still being created. Try again shortly.", ErrorType.Conflict);

    public static Task<Result<Preset>> FindPresetAsync(this ILearningDbContext db, Guid id, CancellationToken cancellationToken) =>
        PresetId.Create(id).OnSuccessAsync(async Task<Result<Preset>> (presetId) =>
            await db.Presets.SingleOrDefaultAsync(preset => preset.Id == presetId, cancellationToken) is { } preset ? preset : NotFoundError);

    public static async Task<Result<Preset>> FindDefaultPresetAsync(this ILearningDbContext db, CancellationToken cancellationToken) =>
        await db.Presets.SingleOrDefaultAsync(preset => preset.IsDefault, cancellationToken) is { } preset ? preset : MissingDefaultError;

    public static Task<Result<PresetId>> FindKnownPresetIdAsync(this ILearningDbContext db, Guid id, CancellationToken cancellationToken) =>
        PresetId.Create(id).OnSuccessAsync(async Task<Result<PresetId>> (presetId) =>
            await db.Presets.AnyAsync(preset => preset.Id == presetId, cancellationToken) ? presetId : UnknownError);
}
