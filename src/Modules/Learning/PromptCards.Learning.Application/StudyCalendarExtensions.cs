using PromptCards.Identity.Contracts;
using PromptCards.Scheduling;

namespace PromptCards.Learning.Application;

internal static class StudyCalendarExtensions
{
    public static async Task<StudyCalendar> GetCalendarAsync(this IStudyDaySettingsProvider provider, CancellationToken cancellationToken)
    {
        var settings = await provider.GetAsync(cancellationToken);

        return new StudyCalendar(TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone), settings.DayStartHour);
    }
}
