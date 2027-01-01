using Mediator;

using Microsoft.EntityFrameworkCore;

using PromptCards.Identity.Contracts;
using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.Entities;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Scheduling;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Application.Commands;

public sealed class AnswerPromptHandler(
    ILearningDbContext db, IStudyDaySettingsProvider settingsProvider, DueScheduleLoader dueScheduleLoader, TimeProvider timeProvider)
    : ICommandHandler<AnswerPromptCommand, AnswerPromptResult>
{
    public static readonly Error UnknownRatingError = new(
        "answer.unknown-rating", $"The rating must be one of: {WireName.List<Rating>()}.");

    public async ValueTask<AnswerPromptResult> Handle(AnswerPromptCommand command, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var promptId = PromptId.Create(command.PromptId);
        var parsed = Parse(command, now);
        var valid = Result.Combine(promptId, parsed);
        if (valid.IsFailure)
        {
            return Refuse(command, valid.Error);
        }

        var (id, answer) = (promptId.Value, parsed.Value);
        if (await db.ReviewEvents.AnyAsync(known => known.ClientEventId == answer.ClientEventId, cancellationToken))
        {
            return new AnswerPromptResult(command.ClientEventId, AnswerPromptResult.Duplicate);
        }

        if (await db.Prompts.SingleOrDefaultAsync(found => found.Id == id, cancellationToken) is not { } prompt
            || await db.Cards.Include(found => found.Tags).SingleOrDefaultAsync(found => found.Id == prompt.CardId, cancellationToken) is not { } card)
        {
            return new AnswerPromptResult(command.ClientEventId, AnswerPromptResult.Deleted);
        }

        if (answer.ContentVersion != prompt.ContentVersion)
        {
            db.Append(prompt.RecordStale(answer));
            return new AnswerPromptResult(command.ClientEventId, AnswerPromptResult.Stale);
        }

        var applied = await ApplyAsync(answer, prompt, card, now, cancellationToken);

        return applied.IsFailure ? Refuse(command, applied.Error) : applied.Value;
    }

    private static AnswerPromptResult Refuse(AnswerPromptCommand command, Error error) =>
        new(command.ClientEventId, AnswerPromptResult.Invalid, Error: new AnswerProblem(error.Code, error.Message));

    private static Result<Answer> Parse(AnswerPromptCommand command, DateTimeOffset now)
    {
        var rating = WireName.Parse<Rating>(command.Rating) is { } known ? (Result<Rating>)known : UnknownRatingError;

        return rating.OnSuccess(value => Answer.Create(
            command.ClientEventId, command.ContentVersion, value, command.AnsweredAt, now, command.DurationMs, command.DeviceId));
    }

    private static PromptOutcomes? GetOutcomes(Prompt prompt, ReplayRules rules, DateTimeOffset now)
    {
        var state = prompt.Schedule.ToPromptState();
        var isInSession = state.State is PromptPhase.Learning or PromptPhase.Relearning
            && !rules.Calendar.IsInterdayLearning(state)
            && !prompt.Overrides.Suspended;
        if (!isInSession)
        {
            return null;
        }

        var answeredAt = state.DueAt > now ? state.DueAt.Value : now;

        return OutcomeDescription.Describe(OutcomeTree.Build(
            prompt.Id.Value, state, answeredAt, rules.Options, rules.Calendar, rules.LoadOn(rules.Calendar.StudyDay(answeredAt))));
    }

    private async Task<Result<AnswerPromptResult>> ApplyAsync(
        Answer answer, Prompt prompt, Card card, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var rules = await GetRulesAsync(answer, prompt, card, now, cancellationToken);
        var later = await GetLaterEventsAsync(answer, prompt, cancellationToken);

        return prompt.Answer(answer, later, rules, card.HasTag(Tag.Leech)).OnSuccess(recorded =>
        {
            db.Append(recorded);
            if (recorded.Reason == ReviewReason.Leech)
            {
                card.AddTag(Tag.Leech, now);
            }

            return new AnswerPromptResult(answer.ClientEventId.Value, AnswerPromptResult.Applied, GetOutcomes(prompt, rules, now));
        });
    }

    private async Task<ReplayRules> GetRulesAsync(
        Answer answer, Prompt prompt, Card card, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var calendar = await settingsProvider.GetCalendarAsync(cancellationToken);
        var preset = await db.Decks
            .Where(deck => deck.Id == card.DeckId)
            .Join(db.Presets, deck => deck.PresetId, preset => preset.Id, (_, preset) => preset)
            .AsNoTracking()
            .SingleAsync(cancellationToken);
        var schedule = await dueScheduleLoader.LoadAsync(
            calendar, calendar.StudyDay(answer.AnsweredAt), calendar.StudyDay(now), [card.Id], cancellationToken);

        return new ReplayRules(
            preset.ToSchedulingOptions(),
            preset.Options.LeechAction,
            calendar,
            day => schedule.LoadOn(day, card.Id, prompt.Id, preset.Options.BuryReviews));
    }

    private Task<List<ReviewEvent>> GetLaterEventsAsync(Answer answer, Prompt prompt, CancellationToken cancellationToken) =>
        db.ReviewEvents
            .Where(later => later.PromptId == prompt.Id && later.ContentVersion == prompt.ContentVersion && later.AnsweredAt > answer.AnsweredAt)
            .Where(later => later.Kind != ReviewKind.Reset && later.Kind != ReviewKind.Stale)
            .OrderBy(later => later.AnsweredAt)
            .ThenBy(later => later.ReceivedAt)
            .ToListAsync(cancellationToken);
}
