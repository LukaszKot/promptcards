using System.Security.Claims;

using Mediator;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

using PromptCards.Identity.Contracts;
using PromptCards.Identity.Infrastructure.Persistence;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Api.Filters;

internal sealed class UserFilter(UserContext userContext, ISender sender, IdentityDbContext identity) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var principal = context.HttpContext.User;
        if (!Guid.TryParse(principal.FindFirstValue("oid"), out var oid) || oid == Guid.Empty)
        {
            context.Result = new UnauthorizedResult();
            return;
        }

        userContext.Set(new UserId(oid));
        try
        {
            await sender.Send(
                new ProvisionUserCommand(principal.FindFirstValue("name")),
                context.HttpContext.RequestAborted);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            identity.ChangeTracker.Clear();
        }

        await next();
    }
}
