using Mediator;

using Microsoft.EntityFrameworkCore;

using PromptCards.Identity.Contracts;
using PromptCards.Identity.Domain.Aggregates;
using PromptCards.Identity.Domain.ValueObjects;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Identity.Application.Commands;

public sealed class ProvisionUserHandler(IIdentityDbContext db, UserContext user, TimeProvider timeProvider)
    : ICommandHandler<ProvisionUserCommand>
{
    public async ValueTask<Unit> Handle(ProvisionUserCommand command, CancellationToken cancellationToken)
    {
        if (!await db.Users.AnyAsync(cancellationToken))
        {
            var displayName = DisplayName.Create(command.DisplayName);
            db.Users.Add(User.Create(user.Id, displayName.IsSuccess ? displayName.Value : null, timeProvider.GetUtcNow()));
        }

        return Unit.Value;
    }
}
