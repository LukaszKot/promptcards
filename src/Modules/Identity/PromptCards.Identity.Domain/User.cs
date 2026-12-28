using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Identity.Domain;

public sealed class User : AggregateRoot<UserId>
{
    public const int DefaultDayStartHour = 4;

    private User(UserId id, string? displayName, IanaTimeZone timeZone, int dayStartHour)
        : base(id)
    {
        DisplayName = displayName;
        TimeZone = timeZone;
        DayStartHour = dayStartHour;
    }

    public string? DisplayName { get; private set; }

    public IanaTimeZone TimeZone { get; private set; }

    public int DayStartHour { get; private set; }

    public static User Create(UserId id, string? displayName, DateTimeOffset now)
    {
        var user = new User(id, displayName, IanaTimeZone.Utc, DefaultDayStartHour);
        user.Raise(new UserCreated(id, now));

        return user;
    }

    public void ChangeTimeZone(IanaTimeZone timeZone) => TimeZone = timeZone;
}
