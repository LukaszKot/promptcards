using PromptCards.SharedKernel.Results;

namespace PromptCards.Identity.Domain.ValueObjects;

public sealed record DayStartHour
{
    public static readonly DayStartHour Default = new(4);

    public static readonly Error OutOfRangeError = new("user.day-start-hour-out-of-range", "The day-start hour must be between 0 and 23.");

    private DayStartHour(int value) => Value = value;

    public int Value { get; }

    public static Result<DayStartHour> Create(int value) =>
        value is >= 0 and <= 23 ? new DayStartHour(value) : OutOfRangeError;
}
