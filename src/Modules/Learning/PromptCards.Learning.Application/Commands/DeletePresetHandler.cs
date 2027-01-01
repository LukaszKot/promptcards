using Mediator;

using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Application.Commands;

public sealed class DeletePresetHandler(ILearningDbContext db, TimeProvider timeProvider) : ICommandHandler<DeletePresetCommand, Result>
{
    public async ValueTask<Result> Handle(DeletePresetCommand command, CancellationToken cancellationToken) =>
        await (await db.FindPresetAsync(command.Id, cancellationToken))
            .OnSuccess(preset => preset.CheckDeletable().OnSuccess(() => preset))
            .OnSuccessAsync(async preset => await (await db.FindDefaultPresetAsync(cancellationToken))
                .OnSuccessAsync(replacement => ReplaceAsync(preset, replacement, cancellationToken)));

    private async Task<Result<Preset>> ReplaceAsync(Preset preset, Preset replacement, CancellationToken cancellationToken)
    {
        var decks = await db.Decks.IgnoreQueryFilters(["SoftDelete"])
            .Where(deck => deck.PresetId == preset.Id)
            .ToListAsync(cancellationToken);
        var now = timeProvider.GetUtcNow();
        decks.ForEach(deck => deck.Update(deck.TakeSnapshot() with { PresetId = replacement.Id }, now));
        db.Presets.Remove(preset);

        return preset;
    }
}
