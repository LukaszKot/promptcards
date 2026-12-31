using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace PromptCards.Api.Filters;

public sealed class WriteConflictFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is DbUpdateConcurrencyException
            or DbUpdateException { InnerException: SqlException { Number: 2601 or 2627 } })
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Conflict",
                Detail = "Something else changed the same data at the same time. Read it again and retry.",
                Extensions = { ["code"] = "write-conflict" },
            })
            {
                StatusCode = StatusCodes.Status409Conflict,
                ContentTypes = { "application/problem+json" },
            };
            context.ExceptionHandled = true;
        }
    }
}
