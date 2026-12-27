using System.Security.Claims;

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

using PromptCards.Identity.Application;
using PromptCards.Identity.Infrastructure.Persistence;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Api.Users;

internal sealed class UserEndpointFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        if (!Guid.TryParse(http.User.FindFirstValue("oid"), out var oid) || oid == Guid.Empty)
        {
            return Results.Unauthorized();
        }

        http.RequestServices.GetRequiredService<UserContext>().Set(new UserId(oid));
        try
        {
            await http.RequestServices.GetRequiredService<UserService>()
                .ProvisionAsync(http.User.FindFirstValue("name"), http.RequestAborted);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            http.RequestServices.GetRequiredService<IdentityDbContext>().ChangeTracker.Clear();
        }

        return await next(context);
    }
}
