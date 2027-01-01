using Mediator;

using Microsoft.AspNetCore.Mvc;

using PromptCards.Api.Controllers.Requests;
using PromptCards.Learning.Contracts;

namespace PromptCards.Api.Controllers;

[ApiController]
[Route("api/decks")]
public sealed class DecksController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<DecksResult>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<DecksResult>> List(CancellationToken cancellationToken) =>
        await sender.Send(new GetDecksQuery(), cancellationToken);

    [HttpPost]
    [ProducesResponseType<CreatedDeck>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<CreatedDeck>> Create(CreateDeckCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : this.Refused(result.Error);
    }

    [HttpPatch("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> Update(Guid id, UpdateDeckRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new UpdateDeckCommand(
                id,
                request.Name,
                request.MovesDeck ? new DeckParent(request.ParentId) : null,
                request.PresetId,
                request.Description),
            cancellationToken);

        return result.IsSuccess ? NoContent() : this.Refused(result.Error);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType<DeletedDecks>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<DeletedDecks>> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeleteDeckCommand(id), cancellationToken);

        return result.IsSuccess ? result.Value : this.Refused(result.Error);
    }

    [HttpPost("{id:guid}/unbury")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> Unbury(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UnburyDeckCommand(id), cancellationToken);

        return result.IsSuccess ? NoContent() : this.Refused(result.Error);
    }
}
