using Microsoft.EntityFrameworkCore;

using PromptCards.Identity.Contracts;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Scheduling;

namespace PromptCards.Learning.Application;

public sealed class StudyQueueLoader(ILearningDbContext db, IStudyDaySettingsProvider settingsProvider, TimeProvider timeProvider)
{
    public async Task<StudyQueues> LoadAsync(
        DeckTree tree, IReadOnlyDictionary<PresetId, Preset> presets, CancellationToken cancellationToken)
    {
        var settings = await settingsProvider.GetAsync(cancellationToken);
        var calendar = new StudyCalendar(TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone), settings.DayStartHour);
        var now = timeProvider.GetUtcNow();
        var today = calendar.StudyDay(now);
        var candidates = await LoadCandidatesAsync(now, calendar.DayStart(today.AddDays(1)), cancellationToken);
        var answered = await LoadAnsweredAsync(calendar.DayStart(today), cancellationToken);
        var decks = tree.InOrder().Select(deck => new QueueDeck(
            deck.Id.Value,
            deck.ParentId?.Value,
            presets[deck.PresetId].Options.ToQueueOptions(),
            answered[deck.Id].Count(state => state.State == PromptPhase.New),
            answered[deck.Id].Count(state => state.State == PromptPhase.Review || calendar.IsInterdayLearning(state))));

        return new StudyQueues(tree, decks, candidates, now, calendar);
    }

    private async Task<List<QueueCandidate>> LoadCandidatesAsync(
        DateTimeOffset now, DateTimeOffset tomorrow, CancellationToken cancellationToken)
    {
        var prompts = await db.Prompts.AsNoTracking()
            .Where(prompt => !prompt.Overrides.Suspended && (prompt.Overrides.BuriedUntil == null || prompt.Overrides.BuriedUntil <= now))
            .Where(prompt => prompt.Schedule.State == PromptPhase.New || prompt.Schedule.DueAt < tomorrow)
            .Select(prompt => new { prompt.Id, prompt.CardId, prompt.Card.DeckId, prompt.Ordinal, prompt.Schedule })
            .ToListAsync(cancellationToken);

        return
        [
            .. prompts.Select(prompt => new QueueCandidate(
                prompt.Id.Value,
                prompt.CardId.Value,
                prompt.DeckId.Value,
                prompt.Ordinal.Value,
                prompt.Schedule.NewPosition?.Value,
                prompt.Schedule.ToPromptState(),
                Suspended: false,
                BuriedUntil: null,
                Trashed: false)),
        ];
    }

    private async Task<ILookup<DeckId, PromptState>> LoadAnsweredAsync(DateTimeOffset dayStart, CancellationToken cancellationToken)
    {
        var answers = await db.ReviewEvents.AsNoTracking()
            .Where(answer => answer.AnsweredAt >= dayStart && answer.StateBefore != null)
            .Where(answer => answer.Kind == ReviewKind.Learn || answer.Kind == ReviewKind.Review || answer.Kind == ReviewKind.Relearn)
            .Join(db.Prompts, answer => answer.PromptId, prompt => prompt.Id, (answer, prompt) => new { prompt.Card.DeckId, answer.StateBefore })
            .ToListAsync(cancellationToken);

        return answers.ToLookup(answer => answer.DeckId, answer => answer.StateBefore!.Schedule.ToPromptState());
    }
}
