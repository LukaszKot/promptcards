using Microsoft.AspNetCore.Mvc;

using PromptCards.Identity.Application;
using PromptCards.Identity.Domain;

namespace PromptCards.Api.Controllers;

[ApiController]
[Route("api/me")]
public sealed class MeController(UserService users) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<MeResponse>> Get(CancellationToken cancellationToken) =>
        MeResponse.From(await users.GetAsync(cancellationToken));

    [HttpPatch]
    public async Task<ActionResult<MeResponse>> Update(UpdateMeRequest request, CancellationToken cancellationToken)
    {
        var result = await users.ChangeTimeZoneAsync(request.TimeZone, cancellationToken);
        if (result.IsFailure)
        {
            return Problem(
                detail: result.Error.Message,
                statusCode: StatusCodes.Status400BadRequest,
                extensions: new Dictionary<string, object?> { ["code"] = result.Error.Code });
        }

        return MeResponse.From(await users.GetAsync(cancellationToken));
    }

    public sealed record UpdateMeRequest(string? TimeZone);

    public sealed record MeResponse(Guid Id, string? DisplayName, string TimeZone, int DayStartHour)
    {
        internal static MeResponse From(User user) => new(user.Id.Value, user.DisplayName, user.TimeZone, user.DayStartHour);
    }
}
