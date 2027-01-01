using System.ComponentModel.DataAnnotations;

using Mediator;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

using PromptCards.Learning.Contracts;

namespace PromptCards.Api.Controllers;

[ApiController]
[Route("api/study")]
public sealed class StudyController(ISender sender) : ControllerBase
{
    private const int MaxAnswers = 100;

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

    [HttpPost("answers")]
    [ProducesResponseType<IReadOnlyList<AnswerPromptResult>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<AnswerPromptResult>>> Answer(
        [FromBody, Length(1, MaxAnswers)] IReadOnlyList<AnswerPromptCommand> answers, CancellationToken cancellationToken)
    {
        if (answers.Contains(null))
        {
            ModelState.AddModelError(nameof(answers), "The list can't contain null.");
            return ValidationProblem();
        }

        var results = new List<AnswerPromptResult>();
        foreach (var answer in answers)
        {
            var result = await sender.Send(answer, cancellationToken);
            if (result.IsFailure)
            {
                return this.Refused(result.Error);
            }

            results.Add(result.Value);
        }

        return results;
    }

    [HttpPost("answers/{clientEventId:guid}/undo")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> Undo(Guid clientEventId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UndoAnswerCommand(clientEventId), cancellationToken);

        return result.IsSuccess ? NoContent() : this.Refused(result.Error);
    }
}
