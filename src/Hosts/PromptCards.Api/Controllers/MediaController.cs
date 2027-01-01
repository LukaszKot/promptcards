using Mediator;

using Microsoft.AspNetCore.Mvc;

using PromptCards.Media.Contracts;

namespace PromptCards.Api.Controllers;

[ApiController]
[Route("api/media")]
public sealed class MediaController(ISender sender) : ControllerBase
{
    [HttpPost]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<UploadedMedia>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<UploadedMedia>> Upload(IFormFile file, CancellationToken cancellationToken)
    {
        await using var content = file.OpenReadStream();
        var result = await sender.Send(new UploadMediaCommand(content), cancellationToken);

        return result.IsSuccess ? result.Value : this.Refused(result.Error);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMediaUrlQuery(id), cancellationToken);

        return result.IsSuccess ? Redirect(result.Value.AbsoluteUri) : this.Refused(result.Error);
    }
}
