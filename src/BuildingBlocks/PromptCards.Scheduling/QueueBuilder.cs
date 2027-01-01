namespace PromptCards.Scheduling;

public static class QueueBuilder
{
    public static readonly TimeSpan LearnAheadLimit = TimeSpan.FromMinutes(20);

    public static StudyQueue Build(
        Guid studiedDeckId,
        IEnumerable<QueueDeck> decks,
        IEnumerable<QueueCandidate> candidates,
        DateTimeOffset now,
        StudyCalendar calendar)
    {
        var limits = new DeckLimits(studiedDeckId, decks);
        var today = calendar.StudyDay(now);
        var available = candidates
            .Where(c => !c.Suspended && !c.Trashed && !(c.BuriedUntil > now))
            .Where(c => c.State.State == PromptPhase.New || DueDay(c) <= today)
            .ToLookup(KindOf);

        var intraday = available[Kind.IntradayLearning]
            .OrderBy(c => c.State.DueAt)
            .ThenBy(c => c.PromptId)
            .ToList();
        var seenCards = intraday.Select(c => c.CardId).ToHashSet();

        var interday = Gather(
            InDueOrder(available[Kind.InterdayLearning]),
            limits.HasRoomForReview, limits.TakeReview, o => o.BuryInterdayLearning);
        var reviews = Gather(
            InDueOrder(available[Kind.Review]),
            limits.HasRoomForReview, limits.TakeReview, o => o.BuryReviews);
        var news = Gather(
            available[Kind.New].OrderBy(c => c.NewPosition).ThenBy(c => c.Ordinal).ThenBy(c => c.PromptId),
            limits.HasRoomForNew, limits.TakeNew, o => o.BuryNew);

        var options = limits.OptionsOf(studiedDeckId);
        var learnAheadEnd = now + LearnAheadLimit;

        return new(
            Mix(Mix(reviews, interday, options.InterdayLearningMix), news, options.NewMix),
            intraday,
            new(news.Count, interday.Count + intraday.Count(c => c.State.DueAt <= learnAheadEnd), reviews.Count));

        DateOnly DueDay(QueueCandidate candidate) => calendar.StudyDay(candidate.State.DueAt!.Value);

        Kind KindOf(QueueCandidate candidate) => candidate.State.State switch
        {
            PromptPhase.New => Kind.New,
            PromptPhase.Review => Kind.Review,
            _ when calendar.IsInterdayLearning(candidate.State) => Kind.InterdayLearning,
            _ => Kind.IntradayLearning,
        };

        IEnumerable<QueueCandidate> InDueOrder(IEnumerable<QueueCandidate> due) => due
            .OrderBy(DueDay)
            .ThenBy(c => DeterministicFuzz.Fraction(c.PromptId, today.DayNumber));

        List<QueueCandidate> Gather(
            IEnumerable<QueueCandidate> ordered,
            Func<Guid, bool> hasRoom,
            Action<Guid> take,
            Func<QueueOptions, bool> buriesSiblings)
        {
            var gathered = new List<QueueCandidate>();
            foreach (var candidate in ordered)
            {
                var isBuried = (candidate.SiblingAnsweredToday || seenCards.Contains(candidate.CardId))
                    && buriesSiblings(limits.OptionsOf(candidate.DeckId));
                if (isBuried || !hasRoom(candidate.DeckId))
                {
                    continue;
                }

                take(candidate.DeckId);
                seenCards.Add(candidate.CardId);
                gathered.Add(candidate);
            }

            return gathered;
        }
    }

    public static IReadOnlyList<DayQueue> BuildDays(
        Guid studiedDeckId,
        IReadOnlyCollection<QueueDeck> decks,
        IReadOnlyCollection<QueueCandidate> candidates,
        DateTimeOffset now,
        StudyCalendar calendar,
        int days)
    {
        var today = calendar.StudyDay(now);
        var withNothingDone = decks.Select(deck => deck with { NewDone = 0, ReviewsDone = 0 }).ToList();
        var tomorrows = candidates.Select(candidate => candidate with { SiblingAnsweredToday = false }).ToList();
        var built = new List<DayQueue> { new(today, now, Build(studiedDeckId, decks, candidates, now, calendar)) };

        while (built.Count < days)
        {
            var earlier = built[^1].Queue;
            var taken = earlier.All.Select(c => c.PromptId).ToHashSet();
            var day = today.AddDays(built.Count);
            var start = calendar.DayStart(day);
            var batch = Build(studiedDeckId, withNothingDone, tomorrows.Where(c => !taken.Contains(c.PromptId)), start, calendar);
            built.Add(new(day, start, Append(earlier, batch, start)));
        }

        return built;
    }

    private static StudyQueue Append(StudyQueue earlier, StudyQueue batch, DateTimeOffset now)
    {
        var main = earlier.Main.Concat(batch.Main).ToList();
        var intraday = earlier.IntradayLearning.Concat(batch.IntradayLearning)
            .OrderBy(c => c.State.DueAt)
            .ThenBy(c => c.PromptId)
            .ToList();
        var interday = main.Count(c => c.State.State is PromptPhase.Learning or PromptPhase.Relearning);
        var dueIntraday = intraday.Count(c => c.State.DueAt <= now + LearnAheadLimit);

        return new(
            main,
            intraday,
            new(earlier.Counts.New + batch.Counts.New, interday + dueIntraday, earlier.Counts.Review + batch.Counts.Review));
    }

    private static List<QueueCandidate> Mix(List<QueueCandidate> main, List<QueueCandidate> added, QueueMix mix) =>
        mix switch
        {
            QueueMix.Before => [.. added, .. main],
            QueueMix.After => [.. main, .. added],
            _ => Interleave(main, added),
        };

    private static List<QueueCandidate> Interleave(List<QueueCandidate> main, List<QueueCandidate> added)
    {
        var mixed = new List<QueueCandidate>(main.Count + added.Count);
        var (m, a) = (0, 0);
        while (m < main.Count || a < added.Count)
        {
            var isMainNext = a == added.Count
                || (m < main.Count && (m + 1L) * (added.Count + 1) <= (a + 1L) * (main.Count + 1));
            mixed.Add(isMainNext ? main[m++] : added[a++]);
        }

        return mixed;
    }

    private enum Kind
    {
        New,
        IntradayLearning,
        InterdayLearning,
        Review,
    }
}
