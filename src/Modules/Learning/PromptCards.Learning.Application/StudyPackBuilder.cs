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
                OutcomeDescription.KindOf(candidate.State.State),
                OutcomeDescription.Describe(GetOutcomes(candidate)),
                candidate.State.DueAt)),
        ];

        OutcomeSet GetOutcomes(QueueCandidate candidate)
        {
            var preset = presets[tree.Find(DeckId.Create(candidate.DeckId).Value)!.PresetId];
            var load = dueSchedule.LoadOn(
                day.StudyDay, CardId.Create(candidate.CardId).Value, PromptId.Create(candidate.PromptId).Value, preset.Options.BuryReviews);

            return OutcomeTree.Build(candidate.PromptId, candidate.State, day.StartsAt, preset.ToSchedulingOptions(), calendar, load);
        }
    }
}
