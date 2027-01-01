using Mediator;

using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Results;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Application.Commands;

public sealed class CreatePresetHandler(ILearningDbContext db, UserContext user)
    : ICommandHandler<CreatePresetCommand, Result<CreatedPreset>>
{
    public ValueTask<Result<CreatedPreset>> Handle(CreatePresetCommand command, CancellationToken cancellationToken) =>
        ValueTask.FromResult(PresetName.Create(command.Name)
            .OnSuccess(name => Preset.Create(user.Id, name).Apply(name, command.Options))
            .OnSuccess(preset =>
            {
                db.Presets.Add(preset);

                return new CreatedPreset(preset.Id.Value);
            }));
}
