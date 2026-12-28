using PromptCards.Identity.Domain.Events;
using PromptCards.Identity.Domain.ValueObjects;
using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Identity.Domain.Aggregates;

public sealed class User : AggregateRoot<UserId>
{
    private User(UserId id, IanaTimeZone timeZone, DayStartHour dayStartHour)
        : base(id)
    {
        TimeZone = timeZone;
        DayStartHour = dayStartHour;
    }

    public DisplayName? DisplayName { get; private set; }

    public IanaTimeZone TimeZone { get; private set; }

    public DayStartHour DayStartHour { get; private set; }

    public static User Create(UserId id, DateTimeOffset now)
    {
        var user = new User(id, IanaTimeZone.Utc, DayStartHour.Default);
        user.Raise(new UserCreated(id, now));

        return user;
    }

    public void ChangeDisplayName(DisplayName displayName) => DisplayName = displayName;

    public void ChangeTimeZone(IanaTimeZone timeZone) => TimeZone = timeZone;
}
