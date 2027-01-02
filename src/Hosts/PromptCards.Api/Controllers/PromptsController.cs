using Mediator;

using Microsoft.AspNetCore.Mvc;

using PromptCards.Learning.Contracts;

namespace PromptCards.Api.Controllers;

[ApiController]
[Route("api/prompts")]
public sealed class PromptsController(ISender sender) : ControllerBase
{
    [HttpPost("actions")]
    [ProducesResponseType<ChangePromptsResult>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<ChangePromptsResult>> Change(ChangePromptsCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess ? result.Value : this.Refused(result.Error);
    }
}
