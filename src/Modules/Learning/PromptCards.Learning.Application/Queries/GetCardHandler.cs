using Mediator;

using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Application.Queries;

public sealed class GetCardHandler(ILearningDbContext db) : IQueryHandler<GetCardQuery, Result<CardDetails>>
{
    public async ValueTask<Result<CardDetails>> Handle(GetCardQuery query, CancellationToken cancellationToken) =>
        await (await db.FindCardAsync(query.Id, cancellationToken)).OnSuccessAsync(async Task<Result<CardDetails>> (card) =>
        {
            var prompts = await db.Prompts.AsNoTracking()
                .Where(prompt => prompt.CardId == card.Id)
                .OrderBy(prompt => prompt.Ordinal)
                .ToListAsync(cancellationToken);

            return Describe(card, prompts);
        });

    private static CardDetails Describe(Card card, IEnumerable<Prompt> prompts) => new(
        card.Id.Value,
        card.DeckId.Value,
        WireName.Of(card.Type),
        new CardFieldSet(card.Fields.Front, card.Fields.Back, card.Fields.Text, card.Fields.Extra, card.Fields.AddReverse),
        [.. card.Tags.Select(tag => tag.Tag.Value).Order(StringComparer.OrdinalIgnoreCase)],
        WireName.Of(card.Source),
        card.CreatedAt,
        card.UpdatedAt,
        [.. prompts.Select(Describe)]);

    private static PromptDetails Describe(Prompt prompt) => new(
        prompt.Id.Value,
        prompt.Ordinal.Value,
        prompt.ContentVersion.Value,
        prompt.Content.Question.Value,
        prompt.Content.Answer.Value,
        WireName.Of(prompt.Schedule.State),
        prompt.Schedule.DueAt,
        prompt.Schedule.ScheduledDays.Value,
        prompt.Schedule.Reps.Value,
        prompt.Schedule.Lapses.Value,
        prompt.Overrides.Suspended,
        prompt.Overrides.BuriedUntil,
        prompt.Overrides.Flag.Value);
}
