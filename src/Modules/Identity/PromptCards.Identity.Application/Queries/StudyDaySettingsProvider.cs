using Microsoft.EntityFrameworkCore;

using PromptCards.Identity.Contracts;

namespace PromptCards.Identity.Application.Queries;

public sealed class StudyDaySettingsProvider(IIdentityDbContext db) : IStudyDaySettingsProvider
{
    public async Task<StudyDaySettings> GetAsync(CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking().SingleAsync(cancellationToken);

        return new StudyDaySettings(user.TimeZone.Name, user.DayStartHour.Value);
    }
}
