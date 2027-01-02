using System.Linq.Expressions;

using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Scheduling;

namespace PromptCards.Learning.Application.Search;

internal static class PromptValues
{
    private const int SecondsPerDay = 24 * 60 * 60;

    public static readonly Expression<Func<Prompt, double?>> Interval = prompt => prompt.Schedule.ScheduledDays.Value;

    public static readonly Expression<Func<Prompt, double?>> Lapses = prompt => prompt.Schedule.Lapses.Value;

    public static readonly Expression<Func<Prompt, double?>> Reps = prompt => prompt.Schedule.Reps.Value;

    public static readonly Expression<Func<Prompt, double?>> Stability = prompt => prompt.Schedule.Memory!.Stability;

    public static readonly Expression<Func<Prompt, double?>> Difficulty = prompt => prompt.Schedule.Memory!.Difficulty;

    public static Expression<Func<Prompt, double?>> RetrievabilityOn(DateTimeOffset nextDayStart)
    {
        var (factor, decay) = (Fsrs6.Factor, Fsrs6.Decay);

        return prompt => Math.Pow(
            1 + (factor
                * Math.Max(0, (LearningFunctions.SecondsBetween(prompt.Schedule.LastReviewedAt, nextDayStart)!.Value - 1) / SecondsPerDay)
                / prompt.Schedule.Memory!.Stability),
            -decay);
    }

    public static double? GetRetrievability(PromptSchedule schedule, DateTimeOffset nextDayStart)
    {
        if (schedule is not { Memory: { } memory, LastReviewedAt: { } reviewedAt })
        {
            return null;
        }

        var blocks = Math.Ceiling((nextDayStart - reviewedAt) / TimeSpan.FromDays(1));

        return Fsrs6.Retrievability((int)Math.Max(0, blocks - 1), memory.Stability);
    }
}
