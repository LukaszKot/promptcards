using Mediator;

using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Application.Commands;

public sealed class UpdatePresetHandler(ILearningDbContext db) : ICommandHandler<UpdatePresetCommand, Result>
{
    public async ValueTask<Result> Handle(UpdatePresetCommand command, CancellationToken cancellationToken) =>
        (await db.FindPresetAsync(command.Id, cancellationToken)).OnSuccess(preset => Change(preset, command));

    private static Result<Preset> Change(Preset preset, UpdatePresetCommand command)
    {
        var name = command.Name is null ? preset.Name : PresetName.Create(command.Name);

        return name.OnSuccess(value => preset.Apply(value, command.Options));
    }
}
