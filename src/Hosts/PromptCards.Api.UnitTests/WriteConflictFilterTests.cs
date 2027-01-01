using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

using PromptCards.Api.Filters;

namespace PromptCards.Api.UnitTests;

public class WriteConflictFilterTests
{
    [Fact]
    public void A_lost_race_becomes_a_409_with_a_code()
    {
        var context = Handle(new DbUpdateConcurrencyException());

        Assert.True(context.ExceptionHandled);
        var result = Assert.IsType<ObjectResult>(context.Result);
        Assert.Equal(StatusCodes.Status409Conflict, result.StatusCode);
        Assert.Equal("write-conflict", Assert.IsType<ProblemDetails>(result.Value).Extensions["code"]);
    }

    [Fact]
    public void Any_other_failure_stays_an_exception()
    {
        Assert.False(Handle(new DbUpdateException()).ExceptionHandled);
        Assert.False(Handle(new InvalidOperationException()).ExceptionHandled);
    }

    private static ExceptionContext Handle(Exception exception)
    {
        var context = new ExceptionContext(new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor()), [])
        {
            Exception = exception,
        };
        new WriteConflictFilter().OnException(context);

        return context;
    }
}
