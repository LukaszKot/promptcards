using System.Net;
using System.Text.Json;
using System.Web;

using PromptCards.IntegrationTests.Cards;
using PromptCards.IntegrationTests.Media;
using PromptCards.Learning.Contracts;
using PromptCards.Scheduling;

namespace PromptCards.IntegrationTests.Study;

[Collection(ApiCollection.Name)]
public class StudyPackTests(ApiFixture fixture)
{
    private const int SiblingDay = 32;

    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private static readonly StudyCalendar Calendar = new(TimeZoneInfo.Utc);
    private static readonly DateOnly Today = Calendar.StudyDay(Now);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_pack_holds_the_queue_the_content_and_every_outcome()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Hedy);
        var deckId = await api.CreateDeckAsync();
        var newCard = Assert.Single(await api.CreateCardsAsync(deckId, 1));
        var reviewCard = Assert.Single(await api.CreateCardsAsync(deckId, 1));
        await api.ReviewAsync(reviewCard, DayStart(0), DayStart(-10));

        var download = await api.DownloadAsync(deckId);

        var pack = Assert.Single(download.Packs);
        Assert.NotEqual(Guid.Empty, pack.PackId);
        Assert.Equal((Today, DayStart(1)), (pack.StudyDay, pack.ExpiresAt));
        Assert.InRange(pack.GeneratedAt, Now.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(1));
        Assert.Equal(new StudyPackCounts(1, 0, 1), pack.Counts);
        Assert.Empty(pack.Learning);
        Assert.Equal(["new", "review"], pack.Queue.Select(item => item.Kind).Order());

        foreach (var cardId in new[] { newCard, reviewCard })
        {
            var expected = Assert.Single((await api.Cards.GetAsync(cardId)).Prompts);
            var prompt = Assert.Single(download.Prompts, prompt => prompt.CardId == cardId);
            Assert.Equal((expected.Id, expected.ContentVersion), (prompt.PromptId, prompt.ContentVersion));
            Assert.Equal(new StudyPackHtml(expected.Question, expected.Answer), prompt.Html);
            Assert.Empty(prompt.Media);
            Assert.Equal(expected.DueAt, Assert.Single(pack.Queue, item => item.PromptId == expected.Id).DueAt);
        }

        var outcomes = pack.Queue.Single(item => item.Kind == "new").Outcomes;
        Assert.Equal(["1m", "6m", "10m"], [outcomes.Again.Label, outcomes.Hard.Label, outcomes.Good.Label]);
        Assert.Equal(("learning", 600, null), (outcomes.Good.Result, outcomes.Good.DelaySeconds, outcomes.Good.DueDay));
        Assert.Equal(("review", null, null), (outcomes.Easy.Result, outcomes.Easy.DelaySeconds, outcomes.Easy.Next));
        Assert.True(outcomes.Easy.DueDay > Today);
        Assert.NotNull(outcomes.Again.Next!.Again.Next);
        Assert.Null(outcomes.Again.Next.Again.Next.Again.Next);
    }

    [Fact]
    public async Task Values_that_do_not_apply_are_left_out()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Hedy);
        var deckId = await api.CreateDeckAsync();
        await api.CreateCardsAsync(deckId, 1);

        var json = await (await api.GetAsync(deckId)).Content.ReadAsStringAsync(Cancellation);

        Assert.Contains("\"kind\":\"new\"", json);
        Assert.DoesNotContain("null", json);
    }

    [Fact]
    public async Task Each_later_day_adds_its_own_batch_and_content_is_sent_once()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Hedy);
        var deckId = await api.CreateDeckAsync(new { newPerDay = 1 });
        await api.CreateCardsAsync(deckId, 4);
        var tomorrows = Assert.Single(await api.CreateCardsAsync(deckId, 1));
        await api.ReviewAsync(tomorrows, DayStart(1), DayStart(-9));

        var download = await api.DownloadAsync(deckId, 3);

        Assert.Equal([Today, Today.AddDays(1), Today.AddDays(2)], download.Packs.Select(pack => pack.StudyDay));
        Assert.Equal([new(1, 0, 0), new(2, 0, 1), new(3, 0, 1)], download.Packs.Select(pack => pack.Counts));
        var ids = download.Packs.Select(pack => pack.Queue.Select(item => item.PromptId).ToList()).ToList();
        Assert.Equal(ids[0], ids[1].Take(ids[0].Count));
        Assert.Equal(ids[1], ids[2].Take(ids[1].Count));
        Assert.Equal(ids[2].Order(), download.Prompts.Select(prompt => prompt.PromptId).Order());
        Assert.Equal(3, download.Packs.Select(pack => pack.PackId).Distinct().Count());
    }

    [Fact]
    public async Task Buried_prompts_and_siblings_come_back_the_next_day()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Hedy);
        var deckId = await api.CreateDeckAsync();
        await api.CreateCardsAsync(deckId, 1, "basicReverse");
        var buried = Assert.Single(await api.CreateCardsAsync(deckId, 1));
        await api.BuryAsync(buried, DayStart(1));

        var download = await api.DownloadAsync(deckId, 2);

        Assert.Equal([1, 3], download.Packs.Select(pack => pack.Queue.Count));
    }

    [Fact]
    public async Task Each_prompt_follows_the_preset_of_its_own_deck()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Hedy);
        var root = CardsApi.Unique("Root");
        var rootId = await api.Decks.CreateDeckAsync(root);
        var childId = await api.Decks.CreateDeckAsync($"{root}::A", await api.Decks.CreatePresetAsync(new { learningSteps = "5m" }));
        await api.CreateCardsAsync(childId, 1);

        var download = await api.DownloadAsync(rootId);

        Assert.Equal("5m", Assert.Single(Assert.Single(download.Packs).Queue).Outcomes.Again.Label);
    }

    [Fact]
    public async Task Images_have_signed_URLs_that_last_a_day_and_missing_ones_are_left_out()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Hedy);
        var deckId = await api.CreateDeckAsync();
        var (first, second) = (MediaApi.UniquePng(), MediaApi.UniquePng());
        var (question, answer) = (await api.Cards.UploadAsync(first), await api.Cards.UploadAsync(second));
        await api.Cards.CreateAsync(new
        {
            deckId,
            type = "basic",
            fields = new { front = CardsApi.Unique($"{question.Markdown} ![](media:{Guid.NewGuid()})"), back = $"{answer.Markdown} {question.Markdown}" },
        });

        var media = Assert.Single((await api.DownloadAsync(deckId)).Prompts).Media;

        Assert.Equal(new[] { question.Id, answer.Id }.Order(), media.Select(item => item.Id).Order());
        using var http = new HttpClient();
        foreach (var (id, bytes) in new[] { (question.Id, first), (answer.Id, second) })
        {
            var url = media.Single(item => item.Id == id).Url;
            var query = HttpUtility.ParseQueryString(url.Query);
            Assert.Equal("r", query["sp"]);
            Assert.InRange(DateTimeOffset.Parse(query["se"]!) - DateTimeOffset.UtcNow, TimeSpan.FromHours(23.9), TimeSpan.FromHours(24.1));
            var reachable = new UriBuilder(url) { Host = fixture.BlobEndpoint.Host, Port = fixture.BlobEndpoint.Port }.Uri;
            Assert.Equal(bytes, await http.GetByteArrayAsync(reachable, Cancellation));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Due_days_are_balanced_over_the_whole_schedule_and_avoid_siblings_when_burying_is_on(bool buryReviews)
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Jean);
        await api.Cards.ExecuteAsync("UPDATE learning.Prompts SET Suspended = 1 WHERE UserId = @user");
        var deckId = await api.CreateDeckAsync(new { buryReviews });
        var others = await api.CreateCardsAsync(await api.CreateDeckAsync(), 99);
        foreach (var (card, index) in others.Select((card, index) => (card, index)))
        {
            await api.ReviewAsync(card, DayStart(index + 1), DayStart(-10));
        }

        var studied = await api.CreateCardsAsync(deckId, 10, "basicReverse");
        foreach (var card in studied)
        {
            await api.ReviewAsync(card, DayStart(0), DayStart(-10));
            await api.ReviewAsync(card, DayStart(SiblingDay), DayStart(-10), ordinal: 1);
        }

        var download = await api.DownloadAsync(deckId, 2);

        var expected = ExpectedDueDays(download, buryReviews);
        Assert.Equal(20, expected.Count);
        Assert.Equal(expected, ActualDueDays(download));
        Assert.NotEqual(expected, ExpectedDueDays(download, !buryReviews));
    }

    [Theory]
    [InlineData("&days=0")]
    [InlineData("&days=8")]
    public async Task Days_outside_1_to_7_are_refused(string days)
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Hedy);

        await api.Cards.AssertRefusedAsync(
            await api.GetAsync(api.Cards.DeckId, days), HttpStatusCode.BadRequest, "study.days-out-of-range");
    }

    [Fact]
    public async Task A_deck_that_is_missing_or_another_user_s_is_not_found()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Hedy);
        using var other = await StudyApi.ForAsync(fixture, ApiFixture.Jean);

        foreach (var deckId in new[] { Guid.NewGuid(), other.Cards.DeckId })
        {
            await api.Cards.AssertRefusedAsync(await api.GetAsync(deckId), HttpStatusCode.NotFound, "deck.not-found");
        }
    }

    [Fact]
    public async Task A_deck_is_required()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Hedy);

        Assert.Equal(HttpStatusCode.BadRequest, (await api.Decks.Client.GetAsync("/api/study/pack", Cancellation)).StatusCode);
    }

    [Theory]
    [InlineData("br")]
    [InlineData("gzip")]
    public async Task Responses_are_compressed_when_the_client_accepts_it(string encoding)
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Hedy);
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/study/pack?deckId={api.Cards.DeckId}");
        request.Headers.AcceptEncoding.ParseAdd(encoding);

        var response = await api.Decks.Client.SendAsync(request, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([encoding], response.Content.Headers.ContentEncoding);
    }

    private static List<DateOnly?> ActualDueDays(StudyPackDownload download) =>
        [.. download.Packs.SelectMany(pack => pack.Queue).Select(item => item.Outcomes.Good.DueDay)];

    private static List<DateOnly?> ExpectedDueDays(StudyPackDownload download, bool avoidsSiblings) =>
    [
        .. download.Packs.SelectMany((pack, offset) => pack.Queue.Select(item =>
        {
            var counts = Enumerable.Range(0, 97).Select(day => day + offset).Select(day => day == SiblingDay ? 11 : day is > 0 and < 100 ? 1 : 0);
            var load = new DueLoad([.. counts], avoidsSiblings ? [SiblingDay - offset] : []);
            var state = new PromptState(PromptPhase.Review, null, DayStart(0), 10, new MemoryState(10, 5), DayStart(-10), 3, 0);

            return OutcomeTree.Build(item.PromptId, state, DayStart(offset), Options, Calendar, load).Good.DueDay;
        })),
    ];

    private static SchedulingOptions Options => new()
    {
        LearningSteps = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(10)],
        RelearningSteps = [TimeSpan.FromMinutes(10)],
        DesiredRetention = 0.9,
        MaximumInterval = 36500,
        LeechThreshold = 8,
    };

    private static DateTimeOffset DayStart(int daysFromToday) => Calendar.DayStart(Today.AddDays(daysFromToday));
}
