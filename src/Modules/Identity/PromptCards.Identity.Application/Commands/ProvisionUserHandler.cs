using Mediator;

using Microsoft.EntityFrameworkCore;

using PromptCards.Identity.Contracts;
using PromptCards.Identity.Domain.Aggregates;
using PromptCards.Identity.Domain.ValueObjects;
using PromptCards.SharedKernel.Results;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Identity.Application.Commands;

public sealed class ProvisionUserHandler(IIdentityDbContext db, UserContext user, TimeProvider timeProvider)
    : ICommandHandler<ProvisionUserCommand>
{
    public async ValueTask<Unit> Handle(ProvisionUserCommand command, CancellationToken cancellationToken)
    {
        if (!await db.Users.AnyAsync(cancellationToken))
        {
            var newUser = User.Create(user.Id, timeProvider.GetUtcNow());
            DisplayName.Create(command.DisplayName).OnSuccess(newUser.ChangeDisplayName);
            db.Users.Add(newUser);
        }

        return Unit.Value;
    }
}
