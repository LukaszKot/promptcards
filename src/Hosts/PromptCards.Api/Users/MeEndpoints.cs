using PromptCards.Identity.Application;
using PromptCards.Identity.Domain;

namespace PromptCards.Api.Users;

internal static class MeEndpoints
{
    public static void MapMe(this IEndpointRouteBuilder api)
    {
        api.MapGet("/me", async (UserService users, CancellationToken cancellationToken) =>
            MeResponse.From(await users.GetAsync(cancellationToken)));

        api.MapPatch("/me", async (UpdateMeRequest request, UserService users, CancellationToken cancellationToken) =>
        {
            var result = await users.ChangeTimeZoneAsync(request.TimeZone, cancellationToken);

            return result.IsSuccess
                ? Results.Ok(MeResponse.From(await users.GetAsync(cancellationToken)))
                : Results.Problem(
                    detail: result.Error.Message,
                    statusCode: StatusCodes.Status400BadRequest,
                    extensions: new Dictionary<string, object?> { ["code"] = result.Error.Code });
        });
    }

    private sealed record UpdateMeRequest(string? TimeZone);

    private sealed record MeResponse(Guid Id, string? DisplayName, string TimeZone, int DayStartHour)
    {
        public static MeResponse From(User user) => new(user.Id.Value, user.DisplayName, user.TimeZone, user.DayStartHour);
    }
}
