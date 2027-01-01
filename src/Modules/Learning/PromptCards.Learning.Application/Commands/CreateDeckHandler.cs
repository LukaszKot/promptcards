using Mediator;

using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Results;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Application.Commands;

public sealed class CreateDeckHandler(ILearningDbContext db, UserContext user, TimeProvider timeProvider)
    : ICommandHandler<CreateDeckCommand, Result<CreatedDeck>>
{
    public async ValueTask<Result<CreatedDeck>> Handle(CreateDeckCommand command, CancellationToken cancellationToken)
    {
        var path = DeckPath.Create(command.Name);
        var standard = await db.FindDefaultPresetAsync(cancellationToken);
        var presetId = command.PresetId is { } id
            ? await db.FindKnownPresetIdAsync(id, cancellationToken)
            : standard.OnSuccess(preset => preset.Id);
        var tree = await db.GetDeckTreeAsync(cancellationToken);

        return Result.Combine(path, standard, presetId)
            .OnSuccess(() => tree.Create(user.Id, path.Value, presetId.Value, command.Description, standard.Value, timeProvider.GetUtcNow()))
            .OnSuccess(created =>
            {
                db.Decks.AddRange(created);

                return new CreatedDeck(created[^1].Id.Value);
            });
    }
}
