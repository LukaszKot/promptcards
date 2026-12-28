using Mediator;

using Microsoft.EntityFrameworkCore;

using PromptCards.Identity.Contracts;
using PromptCards.Identity.Domain;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Identity.Application.Commands;

public sealed class ChangeTimeZoneHandler(IIdentityDbContext db) : ICommandHandler<ChangeTimeZoneCommand, Result>
{
    public async ValueTask<Result> Handle(ChangeTimeZoneCommand command, CancellationToken cancellationToken)
    {
        var timeZone = IanaTimeZone.Create(command.TimeZone);
        if (timeZone.IsFailure)
        {
            return timeZone;
        }

        var user = await db.Users.SingleAsync(cancellationToken);
        user.ChangeTimeZone(timeZone.Value);

        return Result.Success();
    }
}
