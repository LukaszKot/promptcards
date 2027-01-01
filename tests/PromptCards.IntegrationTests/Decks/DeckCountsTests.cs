using System.Net.Http.Json;

using PromptCards.IntegrationTests.Cards;
using PromptCards.Scheduling;

namespace PromptCards.IntegrationTests.Decks;

[Collection(ApiCollection.Name)]
public class DeckCountsTests(ApiFixture fixture)
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    [Fact]
    public async Task Each_deck_counts_its_subdecks_within_the_limits()
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Annie);
        var tight = await api.CreatePresetAsync(new { newPerDay = 3, reviewsPerDay = 4 });
        var root = CardsApi.Unique("Root");
        var rootId = await api.CreateDeckAsync(root, tight);
        var childId = await api.CreateDeckAsync($"{root}::A");
        await CreateCardsAsync(api, childId, 5);
        var reviews = await CreateCardsAsync(api, childId, 2);
        await ScheduleAsync(api, "Review", Now.AddDays(-1), Now.AddDays(-5), reviews);

        Assert.Equal(new Counts(5, 0, 2, 7), (await api.GetDeckAsync(childId)).Counts);
        Assert.Equal(new Counts(2, 0, 2, 7), (await api.GetDeckAsync(rootId)).Counts);
    }

    [Fact]
    public async Task Siblings_count_once_when_the_preset_buries_them()
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Annie);
        var burying = await api.CreateDeckAsync(CardsApi.Unique("Burying"));
        var showing = await api.CreateDeckAsync(CardsApi.Unique("Showing"), await api.CreatePresetAsync(new { buryNew = false }));
        await api.CreateCardAsync(burying, "basicReverse");
        await api.CreateCardAsync(showing, "basicReverse");

        Assert.Equal(new Counts(1, 0, 0, 2), (await api.GetDeckAsync(burying)).Counts);
        Assert.Equal(new Counts(2, 0, 0, 2), (await api.GetDeckAsync(showing)).Counts);
    }

    [Fact]
    public async Task Suspended_and_buried_prompts_are_left_out_of_the_queue_counts()
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Annie);
        var deckId = await api.CreateDeckAsync(CardsApi.Unique("Deck"));
        var cards = await CreateCardsAsync(api, deckId, 4);
        await api.Cards.ExecuteAsync("UPDATE learning.Prompts SET Suspended = 1 WHERE CardId = @card", ("@card", cards[0]));
        await api.Cards.ExecuteAsync("UPDATE learning.Prompts SET BuriedUntil = @until WHERE CardId = @card", ("@card", cards[1]), ("@until", Now.AddHours(1)));
        await api.Cards.ExecuteAsync("UPDATE learning.Prompts SET BuriedUntil = @until WHERE CardId = @card", ("@card", cards[2]), ("@until", Now.AddHours(-1)));

        Assert.Equal(new Counts(2, 0, 0, 4, Buried: 1), (await api.GetDeckAsync(deckId)).Counts);
    }

    [Fact]
    public async Task Learning_and_due_reviews_are_counted_and_later_ones_are_not()
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Annie);
        var deckId = await api.CreateDeckAsync(CardsApi.Unique("Deck"));
        var cards = await CreateCardsAsync(api, deckId, 5);
        await ScheduleAsync(api, "Learning", Now, Now, cards[0]);
        await ScheduleAsync(api, "Relearning", Now.AddDays(-1), Now.AddDays(-3), cards[1]);
        await ScheduleAsync(api, "Review", Now.AddDays(-1), Now.AddDays(-3), cards[2]);
        await ScheduleAsync(api, "Review", Now.AddDays(2), Now.AddDays(-3), cards[3]);

        Assert.Equal(new Counts(1, 2, 1, 5), (await api.GetDeckAsync(deckId)).Counts);
    }

    [Fact]
    public async Task Work_done_today_uses_up_the_limits()
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Annie);
        var presetId = await api.CreatePresetAsync(new { newPerDay = 3, reviewsPerDay = 3, newIgnoresReviewLimit = true });
        var deckId = await api.CreateDeckAsync(CardsApi.Unique("Deck"), presetId);
        var cards = await CreateCardsAsync(api, deckId, 8);
        await ScheduleAsync(api, "Review", Now.AddDays(-1), Now.AddDays(-5), cards[..4]);
        Assert.Equal(new Counts(3, 0, 3, 8), (await api.GetDeckAsync(deckId)).Counts);

        await AnswerAsync(api, cards[0], "Review", Now);
        await AnswerAsync(api, cards[4], "Learn", Now);
        await AnswerAsync(api, cards[5], "Learn", Now.AddDays(-2));

        Assert.Equal(new Counts(2, 0, 2, 8), (await api.GetDeckAsync(deckId)).Counts);
    }

    [Fact]
    public async Task The_day_ends_at_the_user_s_day_start_in_their_time_zone()
    {
        const string zone = "Pacific/Kiritimati";
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Mary);
        var deckId = await api.CreateDeckAsync(CardsApi.Unique("Deck"));
        var cards = await CreateCardsAsync(api, deckId, 2);
        var calendar = new StudyCalendar(TimeZoneInfo.FindSystemTimeZoneById(zone));
        var tomorrow = calendar.DayStart(calendar.StudyDay(Now).AddDays(1));
        await ScheduleAsync(api, "Review", tomorrow.AddMinutes(-1), Now.AddDays(-5), cards[0]);
        await ScheduleAsync(api, "Review", tomorrow, Now.AddDays(-5), cards[1]);

        await SetTimeZoneAsync(api, zone);
        var counts = (await api.GetDeckAsync(deckId)).Counts;
        await SetTimeZoneAsync(api, "UTC");

        Assert.Equal(new Counts(0, 0, 1, 2), counts);
    }

    private static async Task SetTimeZoneAsync(DecksApi api, string timeZone) =>
        (await api.Client.PatchAsJsonAsync("/api/me", new { timeZone }, TestContext.Current.CancellationToken)).EnsureSuccessStatusCode();

    private static async Task<Guid[]> CreateCardsAsync(DecksApi api, Guid deckId, int count)
    {
        var created = await api.Cards.CreateAsync(
            [.. Enumerable.Range(0, count).Select(_ => new { deckId, type = "basic", fields = new { front = CardsApi.Unique("Q"), back = "A" } })]);

        return [.. created.Select(card => card.CardId!.Value)];
    }

    private static async Task ScheduleAsync(DecksApi api, string state, DateTimeOffset dueAt, DateTimeOffset reviewedAt, params Guid[] cards)
    {
        foreach (var card in cards)
        {
            await api.Cards.ExecuteAsync(
                """
                UPDATE learning.Prompts
                SET State = @state, NewPosition = NULL, DueAt = @due, LastReviewedAt = @reviewed, Reps = 1, Stability = 5, Difficulty = 5,
                    Step = IIF(@state = 'Review', NULL, 0), ScheduledDays = IIF(@state = 'Review', 4, 0)
                WHERE UserId = @user AND CardId = @card
                """,
                ("@card", card),
                ("@state", state),
                ("@due", dueAt),
                ("@reviewed", reviewedAt));
        }
    }

    private static async Task AnswerAsync(DecksApi api, Guid cardId, string kind, DateTimeOffset at)
    {
        await api.Cards.ExecuteAsync(
            """
            INSERT learning.ReviewEvents (Id, UserId, PromptId, ContentVersion, Kind, Rating, AnsweredAt, ReceivedAt, StateBeforeJson, StateAfterJson)
            SELECT NEWID(), UserId, Id, ContentVersion, @kind, 'Good', @at, @at, state.Json, state.Json
            FROM learning.Prompts
            CROSS APPLY (SELECT Json = JSON_QUERY((
                SELECT State AS 'Schedule.State', DueAt AS 'Schedule.DueAt', LastReviewedAt AS 'Schedule.LastReviewedAt',
                       ScheduledDays AS 'Schedule.ScheduledDays.Value', Reps AS 'Schedule.Reps.Value', Lapses AS 'Schedule.Lapses.Value',
                       Suspended AS 'Overrides.Suspended', Flag AS 'Overrides.Flag'
                FOR JSON PATH, WITHOUT_ARRAY_WRAPPER))) state
            WHERE UserId = @user AND CardId = @card
            """,
            ("@card", cardId),
            ("@kind", kind),
            ("@at", at));
        if (at == Now)
        {
            await ScheduleAsync(api, "Review", Now.AddDays(5), Now, cardId);
        }
    }
}
