using Microsoft.EntityFrameworkCore;

using PromptCards.Identity.Contracts;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Scheduling;

namespace PromptCards.Learning.Application;

public sealed class StudyQueueLoader(ILearningDbContext db, IStudyDaySettingsProvider settingsProvider, TimeProvider timeProvider)
{
    public async Task<StudyQueues> LoadAsync(
        DeckTree tree, IReadOnlyDictionary<PresetId, Preset> presets, int days, CancellationToken cancellationToken)
    {
        var calendar = await settingsProvider.GetCalendarAsync(cancellationToken);
        var now = timeProvider.GetUtcNow();
        var today = calendar.StudyDay(now);
        var answers = await LoadAnswersAsync(calendar.DayStart(today), cancellationToken);
        var answered = answers.ToLookup(answer => answer.DeckId, answer => answer.Before);
        var candidates = await LoadCandidatesAsync(
            calendar.DayStart(today.AddDays(days)), answers.ToLookup(answer => answer.CardId, answer => answer.PromptId), cancellationToken);
        var decks = tree.InOrder().Select(deck => new QueueDeck(
            deck.Id.Value,
            deck.ParentId?.Value,
            presets[deck.PresetId].Options.ToQueueOptions(),
            answered[deck.Id].Count(state => state.State == PromptPhase.New),
            answered[deck.Id].Count(state => state.State == PromptPhase.Review || calendar.IsInterdayLearning(state))));

        return new StudyQueues(tree, decks, candidates, now, calendar);
    }

    private async Task<List<QueueCandidate>> LoadCandidatesAsync(
        DateTimeOffset end, ILookup<CardId, PromptId> answered, CancellationToken cancellationToken)
    {
        var prompts = await db.Prompts.AsNoTracking()
            .Where(prompt => !prompt.Overrides.Suspended && (prompt.Overrides.BuriedUntil == null || prompt.Overrides.BuriedUntil < end))
            .Where(prompt => prompt.Schedule.State == PromptPhase.New || prompt.Schedule.DueAt < end)
            .Select(prompt => new { prompt.Id, prompt.CardId, prompt.Card.DeckId, prompt.Ordinal, prompt.Schedule, prompt.Overrides.BuriedUntil })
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
                prompt.BuriedUntil,
                Trashed: false)
            {
                SiblingAnsweredToday = answered[prompt.CardId].Any(id => id != prompt.Id),
            }),
        ];
    }

    private async Task<List<TodaysAnswer>> LoadAnswersAsync(DateTimeOffset dayStart, CancellationToken cancellationToken)
    {
        var answers = await db.ReviewEvents.AsNoTracking()
            .Where(answer => answer.AnsweredAt >= dayStart && answer.StateBefore != null)
            .Where(answer => answer.Kind == ReviewKind.Learn || answer.Kind == ReviewKind.Review || answer.Kind == ReviewKind.Relearn)
            .Join(db.Prompts, answer => answer.PromptId, prompt => prompt.Id, (answer, prompt) => new { prompt.Card.DeckId, prompt.CardId, prompt.Id, answer.StateBefore })
            .ToListAsync(cancellationToken);

        return
        [
            .. answers.Select(answer => new TodaysAnswer(
                answer.DeckId, answer.CardId, answer.Id, answer.StateBefore!.Schedule.ToPromptState())),
        ];
    }

    private sealed record TodaysAnswer(DeckId DeckId, CardId CardId, PromptId PromptId, PromptState Before);
}
