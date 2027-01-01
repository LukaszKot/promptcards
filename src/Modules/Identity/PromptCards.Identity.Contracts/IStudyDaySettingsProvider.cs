namespace PromptCards.Identity.Contracts;

public interface IStudyDaySettingsProvider
{
    Task<StudyDaySettings> GetAsync(CancellationToken cancellationToken);
}
