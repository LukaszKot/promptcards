using Microsoft.EntityFrameworkCore;

using PromptCards.Identity.Contracts;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.SharedKernel.Messaging;
using PromptCards.SharedKernel.Results;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.Application;

public sealed class CreateDefaultDeckAndPreset(ILearningDbContext db, UserContext user) : IIntegrationEventHandler<UserCreatedEvent>
{
    public async Task<Result> HandleAsync(UserCreatedEvent integrationEvent, CancellationToken cancellationToken)
    {
        if (!await db.Presets.AnyAsync(preset => preset.IsDefault, cancellationToken))
        {
            var preset = Preset.CreateDefault(user.Id);
            db.Presets.Add(preset);
            db.Decks.Add(Deck.CreateDefault(user.Id, preset, integrationEvent.OccurredAt));
        }

        return Result.Success();
    }
}
