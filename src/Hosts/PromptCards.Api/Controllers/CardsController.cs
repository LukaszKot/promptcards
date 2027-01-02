using Mediator;

using Microsoft.AspNetCore.Mvc;

using PromptCards.Api.Controllers.Requests;
using PromptCards.Learning.Contracts;

namespace PromptCards.Api.Controllers;

[ApiController]
[Route("api/cards")]
public sealed class CardsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<SearchCardsResult>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<SearchCardsResult>> Search(
        CancellationToken cancellationToken,
        string? q = null,
        string mode = "cards",
        string sort = "created",
        string direction = "desc",
        string? cursor = null,
        int limit = 50)
    {
        var result = await sender.Send(new SearchCardsQuery(q, mode, sort, direction, cursor, limit), cancellationToken);

        return result.IsSuccess ? result.Value : this.Refused(result.Error);
    }

    [HttpPost]
    [ProducesResponseType<CreateCardsResult>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<CreateCardsResult>> Create(CreateCardsCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess ? result.Value : this.Refused(result.Error);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<CardDetails>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<CardDetails>> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCardQuery(id), cancellationToken);

        return result.IsSuccess ? result.Value : this.Refused(result.Error);
    }

    [HttpPatch("{id:guid}")]
    [ProducesResponseType<UpdateCardResult>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<UpdateCardResult>> Update(Guid id, UpdateCardRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new UpdateCardCommand(id, request.DeckId, request.Type, request.Fields, request.Tags, request.ExpectedUpdatedAt),
            cancellationToken);

        return result.IsSuccess ? result.Value : this.Refused(result.Error);
    }

    [HttpPost("preview")]
    [ProducesResponseType<CardPreview>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<CardPreview>> Preview(PreviewCardQuery query, CancellationToken cancellationToken)
    {
        var result = await sender.Send(query, cancellationToken);

        return result.IsSuccess ? result.Value : this.Refused(result.Error);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeleteCardCommand(id), cancellationToken);

        return result.IsSuccess ? NoContent() : this.Refused(result.Error);
    }
}
