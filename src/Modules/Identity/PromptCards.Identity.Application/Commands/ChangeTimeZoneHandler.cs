using Mediator;

using Microsoft.EntityFrameworkCore;

using PromptCards.Identity.Contracts;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Identity.Application.Commands;

public sealed class ChangeTimeZoneHandler(IIdentityDbContext db) : ICommandHandler<ChangeTimeZoneCommand, Result>
{
    public async ValueTask<Result> Handle(ChangeTimeZoneCommand command, CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleAsync(cancellationToken);

        return user.ChangeTimeZone(command.TimeZone);
    }
}
