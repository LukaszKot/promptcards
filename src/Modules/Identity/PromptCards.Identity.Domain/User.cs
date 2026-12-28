using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Identity.Domain;

public sealed class User : AggregateRoot<UserId>
{
    private User(UserId id, string? displayName, IanaTimeZone timeZone, DayStartHour dayStartHour)
        : base(id)
    {
        DisplayName = displayName;
        TimeZone = timeZone;
        DayStartHour = dayStartHour;
    }

    public string? DisplayName { get; private set; }

    public IanaTimeZone TimeZone { get; private set; }

    public DayStartHour DayStartHour { get; private set; }

    public static User Create(UserId id, string? displayName, DateTimeOffset now)
    {
        var user = new User(id, displayName, IanaTimeZone.Utc, DayStartHour.Default);
        user.Raise(new UserCreated(id, now));

        return user;
    }

    public void ChangeTimeZone(IanaTimeZone timeZone) => TimeZone = timeZone;
}
