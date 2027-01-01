using System.Diagnostics;
using System.Net;

using PromptCards.IntegrationTests.Cards;

namespace PromptCards.IntegrationTests.Study;

[Collection(ApiCollection.Name)]
public class AnswersTests(ApiFixture fixture, ITestOutputHelper output)
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_applied_answer_moves_the_prompt_and_returns_fresh_outcomes()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var (card, prompt) = await CreateAsync(api);
        await api.AnswerAsync(Answer(prompt, Now, "again"));
        var answer = Answer(prompt, DateTimeOffset.UtcNow, "good");

        var watch = Stopwatch.StartNew();
        var applied = Assert.Single(await api.AnswerAsync(answer));
        output.WriteLine($"A warm answer took {watch.ElapsedMilliseconds} ms.");

        Assert.Equal((answer.ClientEventId, "applied", null), (applied.ClientEventId, applied.Status, applied.Error));
        Assert.Equal(["1m", "10m"], [applied.NewOutcomes!.Again.Label, applied.NewOutcomes.Hard.Label]);
        Assert.Equal("review", applied.NewOutcomes.Good.Result);
        var stored = await api.GetPromptAsync(card);
        Assert.Equal(("learning", 2, answer.AnsweredAt.AddMinutes(10)), (stored.State, stored.Reps, stored.DueAt!.Value));
    }

    [Fact]
    public async Task A_prompt_that_leaves_the_session_gets_no_outcomes()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var (card, prompt) = await CreateAsync(api);

        var response = await api.PostAnswersAsync(Answer(prompt, Now, "easy"));

        Assert.DoesNotContain("newOutcomes", await response.Content.ReadAsStringAsync(Cancellation));
        Assert.Equal("review", (await api.GetPromptAsync(card)).State);
    }

    [Fact]
    public async Task Every_answer_in_a_batch_gets_its_own_status_in_order()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var (card, prompt) = await CreateAsync(api);
        var (trashed, trashedPrompt) = await CreateAsync(api);
        await api.Cards.Client.DeleteAsync($"/api/cards/{trashed}", Cancellation);
        var first = Answer(prompt, Now.AddMinutes(-3), "again");

        var results = await api.AnswerAsync(
            first,
            first,
            Answer(prompt, Now, "perfect"),
            Answer(prompt, Now, "good", durationMs: -1),
            Answer(prompt, Now, "good", contentVersion: 2),
            Answer(trashedPrompt, Now, "good"),
            Answer(Guid.NewGuid(), Now, "good"),
            Answer(prompt, Now.AddMinutes(-1), "good"));

        Assert.Equal(
            ["applied", "duplicate", "invalid", "invalid", "stale", "deleted", "deleted", "applied"], results.Select(result => result.Status));
        Assert.Equal(["answer.unknown-rating", "review.negative-duration"], results.Where(result => result.Error is not null).Select(result => result.Error!.Code));
        Assert.All(results.Where(result => result.Status != "applied"), result => Assert.Null(result.NewOutcomes));
        Assert.Equal(2, (await api.GetPromptAsync(card)).Reps);
        Assert.Equal(3, await CountEventsAsync(api, prompt));
        Assert.Equal(0, await CountEventsAsync(api, trashedPrompt));
    }

    [Fact]
    public async Task Sending_an_answer_again_changes_nothing()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var (card, prompt) = await CreateAsync(api);
        var answer = Answer(prompt, Now, "good");
        await api.AnswerAsync(answer);
        var stored = await api.GetPromptAsync(card);

        await api.AssertStatusesAsync(["duplicate"], answer);

        Assert.Equal(stored, await api.GetPromptAsync(card));
        Assert.Equal(1, await CountEventsAsync(api, prompt));
    }

    [Fact]
    public async Task Two_devices_offline_on_the_same_prompt_give_the_same_result_as_one()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var (card, prompt) = await CreateAsync(api);
        var phone = new[] { Answer(prompt, Now.AddMinutes(-50), "again"), Answer(prompt, Now.AddMinutes(-20), "hard") };
        var laptop = new[] { Answer(prompt, Now.AddMinutes(-40), "good", "laptop"), Answer(prompt, Now.AddMinutes(-10), "again", "laptop") };

        await api.AssertStatusesAsync(["applied", "applied"], [.. laptop]);
        await api.AssertStatusesAsync(["applied", "applied"], [.. phone]);

        var stored = await api.GetPromptAsync(card);
        Assert.Equal(("learning", 4, laptop[1].AnsweredAt.AddMinutes(1)), (stored.State, stored.Reps, stored.DueAt!.Value));
        Assert.Equal(4, await CountEventsAsync(api, prompt));
        Assert.Equal(0, await api.Cards.ScalarAsync<int>(
            """
            SELECT COUNT(*) FROM (
                SELECT StateBeforeJson, LAG(StateAfterJson) OVER (ORDER BY AnsweredAt) AS Previous, ROW_NUMBER() OVER (ORDER BY AnsweredAt) AS Number
                FROM learning.ReviewEvents WHERE UserId = @user AND PromptId = @prompt) events
            WHERE Number > 1 AND StateBeforeJson <> Previous
            """,
            ("@prompt", prompt)));
    }

    [Fact]
    public async Task A_late_answer_before_a_manual_event_keeps_what_the_event_did()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var (card, prompt) = await CreateAsync(api);
        await api.AnswerAsync(Answer(prompt, Now.AddMinutes(-60), "good"));
        await SuspendAsync(api, prompt, Now.AddMinutes(-10));

        await api.AssertStatusesAsync(["applied"], Answer(prompt, Now.AddMinutes(-30), "good"));

        var stored = await api.GetPromptAsync(card);
        Assert.Equal(("review", 2, true), (stored.State, stored.Reps, stored.Suspended));
    }

    [Fact]
    public async Task An_answer_to_a_card_edited_during_an_offline_session_is_stale()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var (card, prompt) = await CreateAsync(api);
        await api.AnswerAsync(Answer(prompt, Now.AddMinutes(-5), "good"));
        var offline = Answer(prompt, Now, "good");
        await api.Cards.UpdateAsync(card, new { fields = new { front = CardsApi.Unique("New"), back = "B" } });

        await api.AssertStatusesAsync(["stale"], offline);
        await api.AssertStatusesAsync(["duplicate"], offline);

        var stored = await api.GetPromptAsync(card);
        Assert.Equal(("new", 0, 2), (stored.State, stored.Reps, stored.ContentVersion));
        Assert.Equal(1, await api.Cards.CountAsync(
            "ReviewEvents", "PromptId = @prompt AND Kind = 'Stale' AND ContentVersion = 1 AND StateBeforeJson IS NULL", ("@prompt", prompt)));

        await api.UndoAsync(offline.ClientEventId);
        Assert.Equal(2, await CountEventsAsync(api, prompt));
        Assert.Equal(stored, await api.GetPromptAsync(card));
    }

    [Fact]
    public async Task An_answer_from_a_slow_clock_still_counts_after_an_edit()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var (card, prompt) = await CreateAsync(api);
        await api.Cards.UpdateAsync(card, new { fields = new { front = CardsApi.Unique("New"), back = "B" } });
        var answer = Answer(prompt, Now.AddHours(-1), "good", contentVersion: 2);

        await api.AssertStatusesAsync(["applied"], answer);
        Assert.Equal(1, (await api.GetPromptAsync(card)).Reps);

        await api.UndoAsync(answer.ClientEventId);
        Assert.Equal("new", (await api.GetPromptAsync(card)).State);
    }

    [Fact]
    public async Task The_time_and_the_duration_are_limited()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var (_, prompt) = await CreateAsync(api);

        await api.AssertStatusesAsync(["applied"], Answer(prompt, Now.AddDays(3), "good", durationMs: 600_000));

        Assert.Equal(1, await api.Cards.CountAsync(
            "ReviewEvents", "PromptId = @prompt AND AnsweredAt = ReceivedAt AND DurationMs = 60000", ("@prompt", prompt)));
    }

    [Fact]
    public async Task Undo_works_back_through_the_answers()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var (card, prompt) = await CreateAsync(api);
        var states = new List<CardPrompt> { await api.GetPromptAsync(card) };
        var answers = new[] { "again", "good", "good" }.Select((rating, index) => Answer(prompt, Now.AddMinutes(index - 10), rating)).ToList();
        foreach (var answer in answers)
        {
            await api.AnswerAsync(answer);
            states.Add(await api.GetPromptAsync(card));
        }

        await api.Cards.AssertRefusedAsync(
            await api.PostUndoAsync(answers[0].ClientEventId), HttpStatusCode.Conflict, "answer.not-latest");

        foreach (var index in new[] { 2, 1, 0 })
        {
            await api.UndoAsync(answers[index].ClientEventId);
            Assert.Equal(states[index], await api.GetPromptAsync(card));
        }

        Assert.Equal(0, await CountEventsAsync(api, prompt));
    }

    [Fact]
    public async Task An_undo_sent_twice_or_for_an_unknown_answer_does_nothing()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var (card, prompt) = await CreateAsync(api);
        var (kept, undone) = (Answer(prompt, Now.AddMinutes(-2), "good"), Answer(prompt, Now, "good"));
        await api.AnswerAsync(kept, undone);

        await api.UndoAsync(undone.ClientEventId);
        await api.UndoAsync(undone.ClientEventId);
        await api.UndoAsync(Guid.NewGuid());

        Assert.Equal(1, (await api.GetPromptAsync(card)).Reps);
        Assert.Equal(1, await CountEventsAsync(api, prompt));
    }

    [Fact]
    public async Task An_answer_before_a_manual_event_or_an_edit_cannot_be_undone()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var (card, prompt) = await CreateAsync(api);
        var (_, suspended) = await CreateAsync(api);
        var (first, second) = (Answer(prompt, Now, "good"), Answer(suspended, Now.AddMinutes(-5), "good"));
        await api.AnswerAsync(first, second);
        await api.Cards.UpdateAsync(card, new { fields = new { front = CardsApi.Unique("New"), back = "B" } });
        await SuspendAsync(api, suspended, Now);

        foreach (var answer in new[] { first, second })
        {
            await api.Cards.AssertRefusedAsync(await api.PostUndoAsync(answer.ClientEventId), HttpStatusCode.Conflict, "answer.not-latest");
        }
    }

    [Fact]
    public async Task An_answer_can_be_undone_while_its_card_is_in_Trash()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var (card, prompt) = await CreateAsync(api);
        var answer = Answer(prompt, Now, "good");
        await api.AnswerAsync(answer);
        await api.Cards.Client.DeleteAsync($"/api/cards/{card}", Cancellation);

        await api.UndoAsync(answer.ClientEventId);

        Assert.Equal(1, await api.Cards.CountAsync("Prompts", "Id = @prompt AND State = 'New' AND Reps = 0", ("@prompt", prompt)));
    }

    [Theory]
    [InlineData("tagAndSuspend", true)]
    [InlineData("tagOnly", false)]
    public async Task A_leech_is_tagged_and_undo_takes_it_back(string leechAction, bool suspended)
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var deck = await api.CreateDeckAsync(new { leechThreshold = 1, leechAction });
        var (card, prompt) = await CreateAsync(api, deck);
        await api.ReviewAsync(card, Now.AddDays(-1), Now.AddDays(-10));
        var lapse = Answer(prompt, Now, "again");

        var applied = Assert.Single(await api.AnswerAsync(lapse));

        Assert.Equal(suspended, applied.NewOutcomes is null);
        Assert.Equal(["leech"], (await api.Cards.GetAsync(card)).Tags);
        Assert.Equal((suspended, 1), ((await api.GetPromptAsync(card)).Suspended, (await api.GetPromptAsync(card)).Lapses));

        await api.UndoAsync(lapse.ClientEventId);

        Assert.Empty((await api.Cards.GetAsync(card)).Tags);
        Assert.Equal((false, 0), ((await api.GetPromptAsync(card)).Suspended, (await api.GetPromptAsync(card)).Lapses));
    }

    [Fact]
    public async Task Undo_keeps_a_leech_tag_that_was_there_before()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var (card, prompt) = await CreateAsync(api, await api.CreateDeckAsync(new { leechThreshold = 1 }));
        await api.Cards.UpdateAsync(card, new { tags = new[] { "Leech" } });
        await api.ReviewAsync(card, Now.AddDays(-1), Now.AddDays(-10));
        var lapse = Answer(prompt, Now, "again");

        await api.AnswerAsync(lapse);
        await api.UndoAsync(lapse.ClientEventId);

        Assert.Equal(["Leech"], (await api.Cards.GetAsync(card)).Tags);
    }

    [Fact]
    public async Task A_sibling_waits_until_tomorrow_unless_the_answer_is_undone()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var deck = await api.CreateDeckAsync();
        var (card, prompt) = await CreateAsync(api, deck, "basicReverse");
        var sibling = (await api.GetPromptAsync(card, ordinal: 2)).Id;
        var answer = Answer(prompt, DateTimeOffset.UtcNow, "easy");
        await api.AnswerAsync(answer);

        var download = await api.DownloadAsync(deck, 2);
        Assert.Empty(download.Packs[0].Queue);
        Assert.Equal([sibling], download.Packs[1].Queue.Select(item => item.PromptId));

        await api.UndoAsync(answer.ClientEventId);

        Assert.Equal([prompt], Assert.Single((await api.DownloadAsync(deck)).Packs).Queue.Select(item => item.PromptId));
    }

    [Fact]
    public async Task Another_user_s_prompts_and_answers_are_out_of_reach()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        using var other = await StudyApi.ForAsync(fixture, ApiFixture.Joan);
        var (card, prompt) = await CreateAsync(api);
        var answer = Answer(prompt, Now, "good");
        await api.AnswerAsync(answer);
        var stored = await api.GetPromptAsync(card);

        await other.AssertStatusesAsync(["deleted"], Answer(prompt, Now, "good"));
        await other.UndoAsync(answer.ClientEventId);

        Assert.Equal(stored, await api.GetPromptAsync(card));
        Assert.Equal(1, await CountEventsAsync(api, prompt));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public async Task A_batch_holds_1_to_100_answers(int count)
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);

        var response = await api.PostAnswersAsync([.. Enumerable.Range(0, count).Select(_ => Answer(Guid.NewGuid(), Now, "good"))]);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_answer_with_missing_values_is_invalid_and_null_is_refused()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var (card, prompt) = await CreateAsync(api);

        await api.AssertStatusesAsync(
            ["invalid", "invalid", "invalid", "applied"],
            new { },
            new { clientEventId = Guid.NewGuid(), promptId = prompt, contentVersion = 1, rating = "good", answeredAt = Now, durationMs = 1 },
            new { clientEventId = Guid.NewGuid(), promptId = prompt, contentVersion = 1, rating = "good", durationMs = 1, deviceId = "phone" },
            Answer(prompt, Now, "good"));
        Assert.Equal(HttpStatusCode.BadRequest, (await api.PostAnswersAsync(Answer(prompt, Now, "good"), null!)).StatusCode);

        Assert.Equal(1, (await api.GetPromptAsync(card)).Reps);
    }

    private static AnswerBody Answer(
        Guid promptId, DateTimeOffset answeredAt, string rating, string deviceId = "phone", int contentVersion = 1, int durationMs = 1500) =>
        new(Guid.NewGuid(), promptId, contentVersion, rating, answeredAt, durationMs, deviceId);

    private static async Task<(Guid CardId, Guid PromptId)> CreateAsync(StudyApi api, Guid? deckId = null, string type = "basic")
    {
        var card = Assert.Single(await api.CreateCardsAsync(deckId ?? api.Cards.DeckId, 1, type));

        return (card, (await api.GetPromptAsync(card)).Id);
    }

    private static Task<int> CountEventsAsync(StudyApi api, Guid promptId) =>
        api.Cards.CountAsync("ReviewEvents", "PromptId = @prompt", ("@prompt", promptId));

    private static Task SuspendAsync(StudyApi api, Guid promptId, DateTimeOffset at) => api.Cards.ExecuteAsync(
        """
        INSERT learning.ReviewEvents (Id, UserId, PromptId, ContentVersion, Kind, AnsweredAt, ReceivedAt, StateBeforeJson, StateAfterJson)
        SELECT TOP 1 NEWID(), UserId, PromptId, ContentVersion, 'Manual', @at, @at, StateAfterJson,
            JSON_MODIFY(StateAfterJson, '$.Overrides.Suspended', CAST(1 AS bit))
        FROM learning.ReviewEvents WHERE UserId = @user AND PromptId = @prompt ORDER BY AnsweredAt DESC;
        UPDATE learning.Prompts SET Suspended = 1 WHERE UserId = @user AND Id = @prompt;
        """,
        ("@prompt", promptId),
        ("@at", at));

    private sealed record AnswerBody(
        Guid ClientEventId, Guid PromptId, int ContentVersion, string Rating, DateTimeOffset AnsweredAt, int DurationMs, string DeviceId);
}
