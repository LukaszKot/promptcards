using Mediator;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

using PromptCards.Learning.Contracts;

namespace PromptCards.Api.Controllers;

[ApiController]
[Route("api/study")]
public sealed class StudyController(ISender sender) : ControllerBase
{
    [HttpGet("pack")]
    [ProducesResponseType<StudyPackDownload>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<StudyPackDownload>> GetPack(
        [BindRequired] Guid deckId, CancellationToken cancellationToken, int days = 1)
    {
        var result = await sender.Send(new GetStudyPackQuery(deckId, days), cancellationToken);

        return result.IsSuccess ? result.Value : this.Refused(result.Error);
    }
}
