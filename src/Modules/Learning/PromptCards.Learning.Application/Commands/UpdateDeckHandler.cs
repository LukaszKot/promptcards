using Mediator;

using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Application.Commands;

public sealed class UpdateDeckHandler(ILearningDbContext db, TimeProvider timeProvider) : ICommandHandler<UpdateDeckCommand, Result>
{
    public async ValueTask<Result> Handle(UpdateDeckCommand command, CancellationToken cancellationToken)
    {
        var tree = await db.GetDeckTreeAsync(cancellationToken);

        return await tree.FindDeck(command.Id).OnSuccessAsync(async Task<Result<Deck>> (deck) =>
        {
            var name = command.Name is null ? deck.Name : DeckName.Create(command.Name);
            var parentId = command.Parent is { Id: { } parent } ? DeckId.Create(parent) : null;
            var presetId = command.PresetId is { } preset ? await db.FindKnownPresetIdAsync(preset, cancellationToken) : deck.PresetId;

            return Result.Combine(name, parentId ?? Result.Success(), presetId)
                .OnSuccess(() => tree.Update(
                    deck,
                    new DeckSnapshot(
                        command.Parent is null ? deck.ParentId : parentId?.Value,
                        name.Value,
                        command.Description ?? deck.Description,
                        presetId.Value),
                    timeProvider.GetUtcNow()))
                .OnSuccess(() => deck);
        });
    }
}
