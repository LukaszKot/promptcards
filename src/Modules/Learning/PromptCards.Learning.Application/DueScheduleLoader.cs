using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Scheduling;

namespace PromptCards.Learning.Application;

public sealed class DueScheduleLoader(ILearningDbContext db)
{
    public async Task<DueSchedule> LoadAsync(
        StudyCalendar calendar, DateOnly first, DateOnly last, IEnumerable<CardId> cards, CancellationToken cancellationToken)
    {
        var start = calendar.DayStart(first.AddDays(1));
        var end = calendar.DayStart(last.AddDays(DeterministicFuzz.LongestBalancedInterval + 1));
        var due = db.Prompts.AsNoTracking()
            .Where(prompt => !prompt.Overrides.Suspended && prompt.Schedule.DueAt >= start && prompt.Schedule.DueAt < end);
        var counts = await due
            .GroupBy(prompt => prompt.Schedule.DueAt)
            .Select(prompts => new { DueAt = prompts.Key, Count = prompts.Count() })
            .ToListAsync(cancellationToken);

        return new DueSchedule(
            counts.GroupBy(group => calendar.StudyDay(group.DueAt!.Value), group => group.Count).ToDictionary(day => day.Key, day => day.Sum()),
            await LoadSiblingsAsync(due, calendar, cards, cancellationToken));
    }

    private static async Task<ILookup<CardId, (PromptId PromptId, DateOnly DueDay)>> LoadSiblingsAsync(
        IQueryable<Prompt> due, StudyCalendar calendar, IEnumerable<CardId> cards, CancellationToken cancellationToken)
    {
        var siblings = new List<(CardId CardId, PromptId PromptId, DateOnly DueDay)>();
        foreach (var ids in cards.Distinct().Chunk(1000))
        {
            var found = await due.Where(prompt => ids.Contains(prompt.CardId))
                .Select(prompt => new { prompt.CardId, prompt.Id, prompt.Schedule.DueAt })
                .ToListAsync(cancellationToken);
            siblings.AddRange(found.Select(prompt => (prompt.CardId, prompt.Id, calendar.StudyDay(prompt.DueAt!.Value))));
        }

        return siblings.ToLookup(sibling => sibling.CardId, sibling => (sibling.PromptId, sibling.DueDay));
    }
}
