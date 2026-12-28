using Mediator;

using Microsoft.AspNetCore.Mvc;

using PromptCards.Identity.Contracts;

namespace PromptCards.Api.Controllers;

[ApiController]
[Route("api/me")]
public sealed class MeController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<Me>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<Me>> Get(CancellationToken cancellationToken) =>
        await sender.Send(new GetMeQuery(), cancellationToken);

    [HttpPatch]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<IActionResult> Update(ChangeTimeZoneCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        if (result.IsFailure)
        {
            return Problem(
                detail: result.Error.Message,
                statusCode: StatusCodes.Status400BadRequest,
                extensions: new Dictionary<string, object?> { ["code"] = result.Error.Code });
        }

        return NoContent();
    }
}
