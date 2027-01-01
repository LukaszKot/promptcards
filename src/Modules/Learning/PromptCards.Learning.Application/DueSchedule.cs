using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Scheduling;

namespace PromptCards.Learning.Application;

public sealed class DueSchedule(
    IReadOnlyDictionary<DateOnly, int> counts, ILookup<CardId, (PromptId PromptId, DateOnly DueDay)> siblings)
{
    public DueLoad LoadOn(DateOnly day, CardId cardId, PromptId promptId, bool avoidsSiblings) =>
        new(CountsFrom(day), avoidsSiblings ? SiblingDaysFrom(day, cardId, promptId) : []);

    private IReadOnlyList<int> CountsFrom(DateOnly day) =>
        [.. Enumerable.Range(0, DeterministicFuzz.LongestBalancedInterval + 1).Select(offset => counts.GetValueOrDefault(day.AddDays(offset)))];

    private IReadOnlyCollection<int> SiblingDaysFrom(DateOnly day, CardId cardId, PromptId promptId) =>
    [
        .. siblings[cardId]
            .Where(sibling => sibling.PromptId != promptId && sibling.DueDay > day)
            .Select(sibling => sibling.DueDay.DayNumber - day.DayNumber),
    ];
}
