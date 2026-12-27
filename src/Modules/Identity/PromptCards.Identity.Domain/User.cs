using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Results;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Identity.Domain;

public sealed class User : AggregateRoot<UserId>
{
    public const string DefaultTimeZone = "UTC";
    public const int DefaultDayStartHour = 4;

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

    public static User Create(UserId id, string? displayName, DateTimeOffset now) => throw new NotImplementedException();

    public Result ChangeTimeZone(string? timeZone) => throw new NotImplementedException();
}
