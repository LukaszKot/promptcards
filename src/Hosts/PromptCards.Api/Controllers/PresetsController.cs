using Mediator;

using Microsoft.AspNetCore.Mvc;

using PromptCards.Api.Controllers.Requests;
using PromptCards.Learning.Contracts;

namespace PromptCards.Api.Controllers;

[ApiController]
[Route("api/presets")]
public sealed class PresetsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PresetsResult>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<PresetsResult>> List(CancellationToken cancellationToken) =>
        await sender.Send(new GetPresetsQuery(), cancellationToken);

    [HttpPost]
    [ProducesResponseType<CreatedPreset>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<CreatedPreset>> Create(CreatePresetCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : this.Refused(result.Error);
    }

    [HttpPatch("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Update(Guid id, UpdatePresetRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UpdatePresetCommand(id, request.Name, request.Options), cancellationToken);

        return result.IsSuccess ? NoContent() : this.Refused(result.Error);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeletePresetCommand(id), cancellationToken);

        return result.IsSuccess ? NoContent() : this.Refused(result.Error);
    }
}
