using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;

using PromptCards.IntegrationTests.Study;

namespace PromptCards.IntegrationTests.Prompts;

[Collection(ApiCollection.Name)]
public class PromptActionsTests(ApiFixture fixture, ITestOutputHelper output)
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Each_action_changes_the_prompt_and_writes_one_manual_event()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var (card, prompt) = await CreateAsync(api);
        await api.ReviewAsync(card, Now.AddDays(3), Now.AddDays(-7));
        var original = await api.GetPromptAsync(card);

        await ChangeAsync(api, new { action = "suspend", promptIds = new[] { prompt } }, prompt);
        Assert.Equal(original with { Suspended = true }, await api.GetPromptAsync(card));
        await ChangeAsync(api, new { action = "unsuspend", promptIds = new[] { prompt } }, prompt);
        Assert.Equal(original, await api.GetPromptAsync(card));

        await ChangeAsync(api, new { action = "bury", promptIds = new[] { prompt } }, prompt);
        Assert.InRange((await api.GetPromptAsync(card)).BuriedUntil!.Value, Now, Now.AddHours(25));
        await ChangeAsync(api, new { action = "unbury", promptIds = new[] { prompt } }, prompt);
        Assert.Equal(original, await api.GetPromptAsync(card));

        await ChangeAsync(api, new { action = "flag", promptIds = new[] { prompt }, flag = 5 }, prompt);
        Assert.Equal(original with { Flag = 5 }, await api.GetPromptAsync(card));

        await ChangeAsync(api, new { action = "setDue", promptIds = new[] { prompt }, due = "0" }, prompt);
        var due = await api.GetPromptAsync(card);
        Assert.Equal(original with { Flag = 5, DueAt = due.DueAt }, due);
        Assert.InRange(due.DueAt!.Value, Now.AddHours(-25), DateTimeOffset.UtcNow);

        await ChangeAsync(api, new { action = "forget", promptIds = new[] { prompt } }, prompt);
        var forgotten = await api.GetPromptAsync(card);
        Assert.Equal(("new", null, 0, 0, 5, 1), (forgotten.State, forgotten.DueAt, forgotten.ScheduledDays, forgotten.Reps, forgotten.Flag, forgotten.ContentVersion));

        await ChangeAsync(api, new { action = "reposition", promptIds = new[] { prompt }, position = "front" }, prompt);

        Assert.Equal(8, await CountManualEventsAsync(api, prompt));
        Assert.Equal(8, await api.Cards.CountAsync(
            "ReviewEvents", "PromptId = @prompt AND StateBeforeJson <> StateAfterJson AND ContentVersion = 1", ("@prompt", prompt)));
    }

    [Fact]
    public async Task A_card_id_means_all_its_prompts_and_an_id_sent_twice_counts_once()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var (card, first) = await CreateAsync(api, type: "basicReverse");
        var second = (await api.GetPromptAsync(card, ordinal: 2)).Id;

        await ChangeAsync(api, new { action = "suspend", promptIds = new[] { second, second }, cardIds = new[] { card } }, first, second);

        Assert.All((await api.Cards.GetAsync(card)).Prompts, prompt => Assert.True(prompt.Suspended));
        Assert.Equal((1, 1), (await CountManualEventsAsync(api, first), await CountManualEventsAsync(api, second)));
    }

    [Fact]
    public async Task An_action_that_changes_nothing_writes_no_event()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var (card, prompt) = await CreateAsync(api);
        await api.ReviewAsync(card, Now.AddDays(3), Now.AddDays(-7));
        var promptIds = new[] { prompt };

        await ChangeAsync(api, new { action = "unsuspend", promptIds });
        await ChangeAsync(api, new { action = "unbury", promptIds });
        await ChangeAsync(api, new { action = "flag", promptIds, flag = 0 });
        await ChangeAsync(api, new { action = "reposition", promptIds, position = "end" });

        Assert.Equal(0, await CountManualEventsAsync(api, prompt));
    }

    [Fact]
    public async Task Suspended_and_buried_prompts_leave_the_queue_until_they_are_released()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var deck = await api.CreateDeckAsync();
        var (suspendedCard, suspended) = await CreateAsync(api, deck);
        var (buriedCard, buried) = await CreateAsync(api, deck);

        await ChangeAsync(api, new { action = "suspend", cardIds = new[] { suspendedCard } }, suspended);
        await ChangeAsync(api, new { action = "bury", cardIds = new[] { buriedCard } }, buried);
        Assert.Empty(await GetQueueAsync(api, deck));
        Assert.Equal([buried], (await api.DownloadAsync(deck, 2)).Packs[1].Queue.Select(item => item.PromptId));

        await ChangeAsync(api, new { action = "unsuspend", cardIds = new[] { suspendedCard } }, suspended);
        await ChangeAsync(api, new { action = "unbury", cardIds = new[] { buriedCard } }, buried);
        Assert.Equal([suspended, buried], await GetQueueAsync(api, deck));
    }

    [Fact]
    public async Task New_prompts_move_to_the_front_or_the_end_in_the_order_sent()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var deck = await api.CreateDeckAsync();
        var cards = await api.CreateCardsAsync(deck, 4);
        var prompts = new List<Guid>();
        foreach (var card in cards)
        {
            prompts.Add((await api.GetPromptAsync(card)).Id);
        }

        await ChangeAsync(
            api,
            new { action = "reposition", promptIds = new[] { prompts[3] }, cardIds = new[] { cards[2] }, position = "front" },
            prompts[2],
            prompts[3]);
        Assert.Equal([prompts[3], prompts[2], prompts[0], prompts[1]], await GetQueueAsync(api, deck));

        await ChangeAsync(api, new { action = "reposition", promptIds = new[] { prompts[2], prompts[3] }, position = "end" }, prompts[2], prompts[3]);
        Assert.Equal([prompts[0], prompts[1], prompts[2], prompts[3]], await GetQueueAsync(api, deck));

        await ChangeAsync(api, new { action = "forget", promptIds = new[] { prompts[1], prompts[0] } }, prompts[0], prompts[1]);
        Assert.Equal([prompts[2], prompts[3], prompts[1], prompts[0]], await GetQueueAsync(api, deck));
    }

    [Fact]
    public async Task A_new_prompt_with_a_due_date_is_reviewed_on_that_day()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var deck = await api.CreateDeckAsync();
        var (card, prompt) = await CreateAsync(api, deck);

        await ChangeAsync(api, new { action = "setDue", promptIds = new[] { prompt }, due = "1" }, prompt);
        var download = await api.DownloadAsync(deck, 2);
        Assert.Empty(download.Packs[0].Queue);
        Assert.Equal([prompt], download.Packs[1].Queue.Select(item => item.PromptId));

        await ChangeAsync(api, new { action = "setDue", promptIds = new[] { prompt }, due = "0" }, prompt);
        Assert.Equal([prompt], await GetQueueAsync(api, deck));
        await api.AssertStatusesAsync(["applied"], Answer(prompt, "good"));
        var stored = await api.GetPromptAsync(card);
        Assert.Equal(("review", 1), (stored.State, stored.Reps));
    }

    [Fact]
    public async Task A_range_gives_each_prompt_a_day_start_within_it()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var cards = await api.CreateCardsAsync(api.Cards.DeckId, 20);
        await ChangeAsync(api, new { action = "bury", cardIds = new[] { cards[0] } }, (await api.GetPromptAsync(cards[0])).Id);
        var tomorrow = (await api.GetPromptAsync(cards[0])).BuriedUntil!.Value;

        var response = await PostAsync(api, new { action = "setDue", cardIds = cards, due = "1-7" });
        Assert.Equal(20, (await ReadAsync(response)).Count);

        foreach (var card in cards)
        {
            var stored = await api.GetPromptAsync(card);
            Assert.Equal("review", stored.State);
            Assert.InRange(stored.ScheduledDays, 1, 7);
            Assert.InRange((stored.DueAt!.Value - tomorrow.AddDays(stored.ScheduledDays - 1)).Duration(), TimeSpan.Zero, TimeSpan.FromHours(1));
        }
    }

    [Fact]
    public async Task An_answer_before_an_action_cannot_be_undone()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var (_, prompt) = await CreateAsync(api);
        var answer = Answer(prompt, "good");
        await api.AnswerAsync(answer);
        await ChangeAsync(api, new { action = "flag", promptIds = new[] { prompt }, flag = 1 }, prompt);

        await api.Cards.AssertRefusedAsync(await api.PostUndoAsync(answer.ClientEventId), HttpStatusCode.Conflict, "answer.not-latest");
    }

    [Fact]
    public async Task Ids_that_are_unknown_in_Trash_or_another_user_s_are_skipped()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        using var other = await StudyApi.ForAsync(fixture, ApiFixture.Joan);
        var (_, prompt) = await CreateAsync(api);
        var (trashed, trashedPrompt) = await CreateAsync(api);
        var (foreign, foreignPrompt) = await CreateAsync(other);
        await api.Cards.Client.DeleteAsync($"/api/cards/{trashed}", Cancellation);

        await ChangeAsync(
            api,
            new
            {
                action = "suspend",
                promptIds = new[] { prompt, trashedPrompt, foreignPrompt, Guid.NewGuid() },
                cardIds = new[] { trashed, foreign, Guid.NewGuid() },
            },
            prompt);

        Assert.False((await other.GetPromptAsync(foreign)).Suspended);
        Assert.Equal(0, await CountManualEventsAsync(api, trashedPrompt));
        Assert.Equal(0, await CountManualEventsAsync(other, foreignPrompt));
    }

    [Fact]
    public async Task An_invalid_request_is_refused_with_a_code()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var (card, prompt) = await CreateAsync(api);
        var original = await api.GetPromptAsync(card);
        var promptIds = new[] { prompt };

        await AssertRefusedAsync(api, new { promptIds }, "prompts.unknown-action");
        await AssertRefusedAsync(api, new { action = "reset", promptIds }, "prompts.unknown-action");
        await AssertRefusedAsync(api, new { action = "setDue", promptIds }, "prompt.invalid-due");
        await AssertRefusedAsync(api, new { action = "setDue", promptIds, due = "7-1" }, "prompt.invalid-due");
        await AssertRefusedAsync(api, new { action = "reposition", promptIds }, "prompts.unknown-position");
        await AssertRefusedAsync(api, new { action = "reposition", promptIds, position = "middle" }, "prompts.unknown-position");
        await AssertRefusedAsync(api, new { action = "flag", promptIds }, "prompt.flag-out-of-range");
        await AssertRefusedAsync(api, new { action = "flag", promptIds, flag = 8 }, "prompt.flag-out-of-range");
        await AssertRefusedAsync(api, new { action = "suspend" }, "prompts.batch-size");

        Assert.Equal(original, await api.GetPromptAsync(card));
        Assert.Equal(0, await CountManualEventsAsync(api, prompt));
    }

    [Fact]
    public async Task A_batch_holds_up_to_1000_ids()
    {
        using var api = await StudyApi.ForAsync(fixture, ApiFixture.Evelyn);
        var deck = await api.CreateDeckAsync();
        var cards = new List<Guid>();
        foreach (var _ in Enumerable.Range(0, 10))
        {
            cards.AddRange(await api.CreateCardsAsync(deck, 100));
        }

        var watch = Stopwatch.StartNew();
        var response = await PostAsync(api, new { action = "forget", cardIds = cards });
        output.WriteLine($"An action on 1,000 prompts took {watch.ElapsedMilliseconds} ms.");

        Assert.Equal(1000, (await ReadAsync(response)).Count);
        await AssertRefusedAsync(api, new { action = "suspend", promptIds = new[] { Guid.NewGuid() }, cardIds = cards }, "prompts.batch-size");
    }

    private static Task<HttpResponseMessage> PostAsync(StudyApi api, object body) =>
        api.Cards.Client.PostAsJsonAsync("/api/prompts/actions", body, Cancellation);

    private static async Task<IReadOnlyList<Guid>> ReadAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<Changed>(Cancellation))!.ChangedPromptIds;
    }

    private static async Task ChangeAsync(StudyApi api, object body, params Guid[] expected) =>
        Assert.Equal(expected.Order(), (await ReadAsync(await PostAsync(api, body))).Order());

    private static async Task AssertRefusedAsync(StudyApi api, object body, string code) =>
        await api.Cards.AssertRefusedAsync(await PostAsync(api, body), HttpStatusCode.BadRequest, code);

    private static async Task<IEnumerable<Guid>> GetQueueAsync(StudyApi api, Guid deckId) =>
        Assert.Single((await api.DownloadAsync(deckId)).Packs).Queue.Select(item => item.PromptId);

    private static Task<int> CountManualEventsAsync(StudyApi api, Guid promptId) =>
        api.Cards.CountAsync("ReviewEvents", "PromptId = @prompt AND Kind = 'Manual'", ("@prompt", promptId));

    private static AnswerBody Answer(Guid promptId, string rating) =>
        new(Guid.NewGuid(), promptId, 1, rating, DateTimeOffset.UtcNow, 1500, "phone");

    private static async Task<(Guid CardId, Guid PromptId)> CreateAsync(StudyApi api, Guid? deckId = null, string type = "basic")
    {
        var card = Assert.Single(await api.CreateCardsAsync(deckId ?? api.Cards.DeckId, 1, type));

        return (card, (await api.GetPromptAsync(card)).Id);
    }

    private sealed record Changed(IReadOnlyList<Guid> ChangedPromptIds);

    private sealed record AnswerBody(
        Guid ClientEventId, Guid PromptId, int ContentVersion, string Rating, DateTimeOffset AnsweredAt, int DurationMs, string DeviceId);
}
