using Microsoft.AspNetCore.Mvc;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Api.Controllers;

internal static class ResultControllerExtensions
{
    public static ObjectResult Refused(this ControllerBase controller, Error error) => controller.Problem(
        detail: error.Message,
        statusCode: error.Type switch
        {
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest,
        },
        extensions: error.Position is { } position
            ? new Dictionary<string, object?> { ["code"] = error.Code, ["position"] = position }
            : new Dictionary<string, object?> { ["code"] = error.Code });
}
