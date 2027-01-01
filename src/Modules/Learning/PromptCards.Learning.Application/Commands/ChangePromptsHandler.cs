using Mediator;

using Microsoft.EntityFrameworkCore;

using PromptCards.Identity.Contracts;
using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.Entities;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Application.Commands;

public sealed class ChangePromptsHandler(ILearningDbContext db, IStudyDaySettingsProvider settingsProvider, TimeProvider timeProvider)
    : ICommandHandler<ChangePromptsCommand, Result<ChangePromptsResult>>
{
    public const int MaxIds = 1000;

    public static readonly Error BatchSizeError = new("prompts.batch-size", $"Send between 1 and {MaxIds} prompt and card ids at a time.");

    public static readonly Error UnknownActionError = new(
        "prompts.unknown-action", $"The action must be one of: {WireName.List<PromptAction>()}.");

    public static readonly Error UnknownPositionError = new(
        "prompts.unknown-position", $"The position must be one of: {WireName.List<QueueEnd>()}.");

    public async ValueTask<Result<ChangePromptsResult>> Handle(ChangePromptsCommand command, CancellationToken cancellationToken) =>
        await Parse(command).OnSuccessAsync(async Task<Result<ChangePromptsResult>> (request) =>
        {
            var prompts = await LoadAsync(request, cancellationToken);
            var changes = await ChangeAsync(request, prompts, cancellationToken);

            return Result.Combine(changes).OnSuccess(() =>
            {
                var events = changes.Select(change => change.Value).Where(change => change.StateBefore != change.StateAfter).ToList();
                db.Append(events);

                return new ChangePromptsResult([.. events.Select(change => change.PromptId.Value)]);
            });
        });

    private static Result<Request> Parse(ChangePromptsCommand command)
    {
        var (prompts, cards) = (command.PromptIds ?? [], command.CardIds ?? []);
        if (prompts.Count + cards.Count is < 1 or > MaxIds)
        {
            return BatchSizeError;
        }

        var promptIds = prompts.Distinct().Select(PromptId.Create).ToArray();
        var cardIds = cards.Distinct().Select(CardId.Create).ToArray();

        return Result.Combine([.. promptIds, .. cardIds])
            .OnSuccess(() => WireName.Parse<PromptAction>(command.Action) is { } known ? (Result<PromptAction>)known : UnknownActionError)
            .OnSuccess(action =>
            {
                var due = action == PromptAction.SetDue ? DueRange.Create(command.Due) : null;
                var end = action == PromptAction.Reposition ? ParsePosition(command.Position) : null;
                var flag = action == PromptAction.Flag ? ParseFlag(command.Flag) : null;

                return Result.Combine(due ?? Result.Success(), end ?? Result.Success(), flag ?? Result.Success())
                    .OnSuccess(() => new Request(
                        action,
                        [.. promptIds.Select(id => id.Value)],
                        [.. cardIds.Select(id => id.Value)],
                        due?.Value,
                        end?.Value,
                        flag?.Value));
            });
    }

    private static Result<QueueEnd> ParsePosition(string? position) =>
        WireName.Parse<QueueEnd>(position) is { } known ? known : UnknownPositionError;

    private static Result<PromptFlag> ParseFlag(int? flag) => flag is { } value ? PromptFlag.Create(value) : PromptFlag.OutOfRangeError;

    private async Task<List<Prompt>> LoadAsync(Request request, CancellationToken cancellationToken)
    {
        var prompts = await db.Prompts
            .Where(prompt => request.PromptIds.Contains(prompt.Id) || request.CardIds.Contains(prompt.CardId))
            .ToListAsync(cancellationToken);
        var sentPrompts = request.PromptIds.Index().ToDictionary(sent => sent.Item, sent => sent.Index);
        var sentCards = request.CardIds.Index().ToDictionary(sent => sent.Item, sent => sentPrompts.Count + sent.Index);

        return [.. prompts.OrderBy(prompt => sentPrompts.TryGetValue(prompt.Id, out var index) ? index : sentCards[prompt.CardId])];
    }

    private async Task<Result<ReviewEvent>[]> ChangeAsync(Request request, List<Prompt> prompts, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        return request.Action switch
        {
            PromptAction.Suspend => Change(prompt => prompt.Suspend(now)),
            PromptAction.Unsuspend => Change(prompt => prompt.Unsuspend(now)),
            PromptAction.Bury => await BuryAsync(),
            PromptAction.Unbury => Change(prompt => prompt.Unbury(now)),
            PromptAction.Forget => await MoveAsync(QueueEnd.End, (prompt, position) => prompt.Forget(position, now)),
            PromptAction.SetDue => await SetDueAsync(request.Due!),
            PromptAction.Reposition => await MoveAsync(request.Position!.Value, (prompt, position) => prompt.Reposition(position, now)),
            _ => Change(prompt => prompt.SetFlag(request.Flag!, now)),
        };

        Result<ReviewEvent>[] Change(Func<Prompt, Result<ReviewEvent>> change) => [.. prompts.Select(change)];

        async Task<Result<ReviewEvent>[]> BuryAsync()
        {
            var calendar = await settingsProvider.GetCalendarAsync(cancellationToken);
            var tomorrow = calendar.DayStart(calendar.StudyDay(now).AddDays(1));

            return Change(prompt => prompt.Bury(tomorrow, now));
        }

        async Task<Result<ReviewEvent>[]> SetDueAsync(DueRange due)
        {
            var calendar = await settingsProvider.GetCalendarAsync(cancellationToken);

            return Change(prompt => prompt.SetDue(due.Pick(Random.Shared), calendar, now));
        }

        async Task<Result<ReviewEvent>[]> MoveAsync(QueueEnd end, Func<Prompt, NewPosition, Result<ReviewEvent>> move)
        {
            var queue = await db.GetNewQueueAsync(cancellationToken);
            var cards = prompts.Select(prompt => prompt.CardId).Distinct().ToList();
            var positions = cards.Index().ToDictionary(
                card => card.Item,
                card => end == QueueEnd.Front ? queue.FrontBefore(cards.Count - 1 - card.Index) : queue.EndAfter(card.Index));

            return Change(prompt => move(prompt, positions[prompt.CardId]));
        }
    }

    private sealed record Request(
        PromptAction Action, List<PromptId> PromptIds, List<CardId> CardIds, DueRange? Due, QueueEnd? Position, PromptFlag? Flag);
}
