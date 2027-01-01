using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Scheduling;

namespace PromptCards.Learning.Application;

internal sealed class StudyPackBuilder(
    DeckTree tree, IReadOnlyDictionary<PresetId, Preset> presets, StudyCalendar calendar, DueSchedule dueSchedule, DateTimeOffset generatedAt)
{
    public StudyPack Build(DayQueue day, IReadOnlySet<Guid> available)
    {
        var dueCounts = dueSchedule.CountsFrom(day.StudyDay);

        return new StudyPack(
            Guid.NewGuid(),
            generatedAt,
            day.StudyDay,
            calendar.DayStart(day.StudyDay.AddDays(1)),
            new StudyPackCounts(day.Queue.Counts.New, day.Queue.Counts.Learning, day.Queue.Counts.Review),
            DescribeItems(day.Queue.Main),
            DescribeItems(day.Queue.IntradayLearning));

        List<StudyPackItem> DescribeItems(IEnumerable<QueueCandidate> candidates) =>
        [
            .. candidates.Where(candidate => available.Contains(candidate.PromptId)).Select(candidate => new StudyPackItem(
                candidate.PromptId,
                KindOf(candidate.State.State),
                Describe(GetOutcomes(candidate)),
                candidate.State.DueAt)),
        ];

        OutcomeSet GetOutcomes(QueueCandidate candidate)
        {
            var preset = presets[tree.Find(DeckId.Create(candidate.DeckId).Value)!.PresetId];
            var siblingDays = preset.Options.BuryReviews
                ? dueSchedule.SiblingDaysFrom(day.StudyDay, CardId.Create(candidate.CardId).Value, PromptId.Create(candidate.PromptId).Value)
                : [];

            return OutcomeTree.Build(
                candidate.PromptId, candidate.State, day.StartsAt, preset.ToSchedulingOptions(), calendar, new DueLoad(dueCounts, siblingDays));
        }
    }

    private static string KindOf(PromptPhase phase) =>
        WireName.Of(phase == PromptPhase.Relearning ? PromptPhase.Learning : phase);

    private static PromptOutcomes Describe(OutcomeSet outcomes) =>
        new(Describe(outcomes.Again), Describe(outcomes.Hard), Describe(outcomes.Good), Describe(outcomes.Easy));

    private static PromptOutcome Describe(Outcome outcome) => new(
        outcome.Label,
        KindOf(outcome.State.State),
        (int?)outcome.Delay?.TotalSeconds,
        outcome.DueDay,
        outcome.Next is { } next ? Describe(next) : null);
}
