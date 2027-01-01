using Mediator;

using Microsoft.EntityFrameworkCore;

using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Media.Contracts;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Application.Queries;

public sealed class GetStudyPackHandler(
    ILearningDbContext db,
    StudyQueueLoader queueLoader,
    DueScheduleLoader dueScheduleLoader,
    IMediaUrlProvider mediaUrls,
    TimeProvider timeProvider) : IQueryHandler<GetStudyPackQuery, Result<StudyPackDownload>>
{
    public static readonly Error DaysOutOfRangeError = new("study.days-out-of-range", "The number of days must be between 1 and 7.");

    private const int MaxDays = 7;

    private static readonly TimeSpan MediaLifetime = TimeSpan.FromHours(24);

    public async ValueTask<Result<StudyPackDownload>> Handle(GetStudyPackQuery query, CancellationToken cancellationToken)
    {
        var tree = await db.GetDeckTreeAsync(cancellationToken);

        return await CheckDays(query.Days)
            .OnSuccess(() => tree.FindDeck(query.DeckId))
            .OnSuccessAsync(async Task<Result<StudyPackDownload>> (deck) => await BuildAsync(tree, deck, query.Days, cancellationToken));
    }

    private static Result CheckDays(int days) => days is >= 1 and <= MaxDays ? Result.Success() : Result.Failure(DaysOutOfRangeError);

    private async Task<StudyPackDownload> BuildAsync(DeckTree tree, Deck studied, int days, CancellationToken cancellationToken)
    {
        var generatedAt = timeProvider.GetUtcNow();
        var presets = await db.Presets.AsNoTracking().ToDictionaryAsync(preset => preset.Id, cancellationToken);
        var queues = await queueLoader.LoadAsync(tree, presets, days, cancellationToken);
        var dayQueues = queues.BuildDays(studied, days);
        var candidates = dayQueues[^1].Queue.All.ToList();
        var dueSchedule = await dueScheduleLoader.LoadAsync(
            queues.Calendar,
            dayQueues[0].StudyDay,
            dayQueues[^1].StudyDay,
            candidates.Select(candidate => CardId.Create(candidate.CardId).Value),
            cancellationToken);
        var prompts = await LoadPromptsAsync(candidates.Select(candidate => PromptId.Create(candidate.PromptId).Value), cancellationToken);
        var available = prompts.Select(prompt => prompt.PromptId).ToHashSet();
        var builder = new StudyPackBuilder(tree, presets, queues.Calendar, dueSchedule, generatedAt);

        return new StudyPackDownload([.. dayQueues.Select(day => builder.Build(day, available))], prompts);
    }

    private async Task<IReadOnlyList<StudyPackPrompt>> LoadPromptsAsync(IEnumerable<PromptId> promptIds, CancellationToken cancellationToken)
    {
        var prompts = new List<(StudyPackPrompt Prompt, IReadOnlyList<Guid> MediaIds)>();
        foreach (var ids in promptIds.Chunk(1000))
        {
            var found = await db.Prompts.AsNoTracking()
                .Where(prompt => ids.Contains(prompt.Id))
                .Select(prompt => new { prompt.Id, prompt.CardId, prompt.ContentVersion, prompt.Content })
                .ToListAsync(cancellationToken);
            prompts.AddRange(found.Select(prompt =>
            {
                var html = new StudyPackHtml(prompt.Content.Question.Value, prompt.Content.Answer.Value);
                var mediaIds = MediaReferences.FindIds(html.Question).Concat(MediaReferences.FindIds(html.Answer)).Distinct().ToList();

                return (new StudyPackPrompt(prompt.Id.Value, prompt.CardId.Value, prompt.ContentVersion.Value, html, []), (IReadOnlyList<Guid>)mediaIds);
            }));
        }

        var urls = await mediaUrls.GetUrlsAsync([.. prompts.SelectMany(prompt => prompt.MediaIds).Distinct()], MediaLifetime, cancellationToken);

        return
        [
            .. prompts.Select(item => item.Prompt with
            {
                Media = [.. item.MediaIds.Where(urls.ContainsKey).Select(id => new StudyPackMedia(id, urls[id]))],
            }),
        ];
    }
}
