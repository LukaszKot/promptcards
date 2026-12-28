namespace PromptCards.Identity.Contracts;

public sealed record Me(Guid Id, string? DisplayName, string TimeZone, int DayStartHour);
