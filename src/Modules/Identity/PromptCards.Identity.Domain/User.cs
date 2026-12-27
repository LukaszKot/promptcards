using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Results;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Identity.Domain;

public sealed class User : AggregateRoot<UserId>
{
    public const string DefaultTimeZone = "UTC";
    public const int DefaultDayStartHour = 4;

    public static readonly Error UnknownTimeZone = new("user.unknown-time-zone", "The time zone isn't a known IANA name.");

    private User(UserId id, string? displayName, string timeZone, int dayStartHour)
        : base(id)
    {
        DisplayName = displayName;
        TimeZone = timeZone;
        DayStartHour = dayStartHour;
    }

    public string? DisplayName { get; private set; }

    public string TimeZone { get; private set; }

    public int DayStartHour { get; private set; }

    public static User Create(UserId id, string? displayName, DateTimeOffset now)
    {
        var user = new User(id, displayName, DefaultTimeZone, DefaultDayStartHour);
        user.Raise(new UserCreated(id, now));

        return user;
    }

    public Result ChangeTimeZone(string? timeZone)
    {
        if (string.IsNullOrEmpty(timeZone) || !TimeZoneInfo.TryFindSystemTimeZoneById(timeZone, out var zone) || !zone.HasIanaId)
        {
            return Result.Failure(UnknownTimeZone);
        }

        TimeZone = timeZone;

        return Result.Success();
    }
}
