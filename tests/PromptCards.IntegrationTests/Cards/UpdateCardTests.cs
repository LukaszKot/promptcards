using System.Net;

namespace PromptCards.IntegrationTests.Cards;

[Collection(ApiCollection.Name)]
public class UpdateCardTests(ApiFixture fixture)
{
    [Fact]
    public async Task Editing_the_back_of_a_reverse_card_restarts_both_prompts()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var front = CardsApi.Unique("Q");
        var card = await api.CreateOneAsync("basicReverse", new { front, back = "A" });
        var before = await api.GetAsync(card.CardId);
        await api.MarkReviewedAsync(card.CardId);
        var lowest = await LowestPositionAsync(api);

        var updated = await api.UpdateAsync(card.CardId, new { fields = new { front, back = "B" } });

        Assert.Equal(card.Prompts, updated.ResetPrompts);
        Assert.Empty(updated.CreatedPrompts);
        Assert.Empty(updated.RemovedPrompts);
        var after = await api.GetAsync(card.CardId);
        Assert.Equal(new Fields(front, "B"), after.Fields);
        Assert.Equal(updated.UpdatedAt, after.UpdatedAt);
        Assert.True(after.UpdatedAt > before.UpdatedAt);
        Assert.All(after.Prompts, prompt =>
        {
            Assert.Equal(
                (2, "new", null, 0, 0, 0),
                (prompt.ContentVersion, prompt.State, prompt.DueAt, prompt.ScheduledDays, prompt.Reps, prompt.Lapses));
            Assert.Equal((true, 2), (prompt.Suspended, prompt.Flag));
            Assert.NotNull(prompt.BuriedUntil);
            Assert.Contains("B", prompt.Question + prompt.Answer);
        });
        Assert.Equal(2, await api.CountAsync(
            "Prompts",
            "CardId = @card AND NewPosition = @position AND Stability IS NULL AND Difficulty IS NULL AND Step IS NULL AND LastReviewedAt IS NULL",
            ("@card", card.CardId!),
            ("@position", lowest - 1)));
    }

    [Fact]
    public async Task A_reset_is_recorded_and_older_events_are_kept()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var front = CardsApi.Unique("Q");
        var card = await api.CreateOneAsync("basic", new { front, back = "A" });
        await api.MarkReviewedAsync(card.CardId);

        await api.UpdateAsync(card.CardId, new { fields = new { front, back = "B" } });

        var prompt = ("@prompt", (object)card.Prompts![0].Id);
        Assert.Equal(2, await api.CountAsync("ReviewEvents", "PromptId = @prompt", prompt));
        Assert.Equal(1, await api.CountAsync("ReviewEvents", "PromptId = @prompt AND ContentVersion = 1 AND Kind = 'Learn'", prompt));
        Assert.Equal(1, await api.CountAsync(
            "ReviewEvents",
            """
            PromptId = @prompt AND ContentVersion = 2 AND Kind = 'Reset' AND Reason = 'content-edit' AND Rating IS NULL
            AND JSON_VALUE(StateBeforeJson, '$.Schedule.State') = 'Review' AND JSON_VALUE(StateAfterJson, '$.Schedule.State') = 'New'
            """,
            prompt));
    }

    [Fact]
    public async Task Adding_a_cloze_number_restarts_the_others_and_puts_the_new_prompt_last()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var text = CardsApi.Unique("{{c1::a}} {{c2::b}}");
        var card = await api.CreateOneAsync("cloze", new { text });
        await api.MarkReviewedAsync(card.CardId);
        await api.CreateOneAsync("basic", new { front = CardsApi.Unique("Q"), back = "A" });
        var highest = await HighestPositionAsync(api);

        var updated = await api.UpdateAsync(card.CardId, new { fields = new { text = text + " {{c3::c}}" } });

        Assert.Equal(card.Prompts, updated.ResetPrompts);
        var added = Assert.Single(updated.CreatedPrompts);
        Assert.Equal(3, added.Ordinal);
        Assert.Equal(highest + 1, await api.ScalarAsync<int>("SELECT NewPosition FROM learning.Prompts WHERE Id = @id", ("@id", added.Id)));
        Assert.Equal([1, 2, 3], (await api.GetAsync(card.CardId)).Prompts.Select(prompt => prompt.Ordinal));
    }

    [Fact]
    public async Task Removing_a_cloze_number_deletes_its_prompt_and_events()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var suffix = CardsApi.Unique("");
        var card = await api.CreateOneAsync("cloze", new { text = "{{c1::a}} {{c2::b}}" + suffix });
        await api.MarkReviewedAsync(card.CardId);

        var updated = await api.UpdateAsync(card.CardId, new { fields = new { text = "{{c1::a}} b" + suffix } });

        var removed = Assert.Single(updated.RemovedPrompts);
        Assert.Equal(card.Prompts![1], removed);
        Assert.Equal(0, await api.CountAsync("Prompts", "Id = @id", ("@id", removed.Id)));
        Assert.Equal(0, await api.CountAsync("ReviewEvents", "PromptId = @id", ("@id", removed.Id)));
    }

    [Fact]
    public async Task Switching_on_AddReverse_keeps_the_first_prompt_s_schedule()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var front = CardsApi.Unique("Q");
        var card = await api.CreateOneAsync("basicOptionalReverse", new { front, back = "A" });
        await api.MarkReviewedAsync(card.CardId);

        var updated = await api.UpdateAsync(card.CardId, new { fields = new { front, back = "A", addReverse = true } });

        Assert.Empty(updated.ResetPrompts);
        Assert.Equal(2, Assert.Single(updated.CreatedPrompts).Ordinal);
        Assert.Equal(["review", "new"], (await api.GetAsync(card.CardId)).Prompts.Select(prompt => prompt.State));
    }

    [Fact]
    public async Task Changing_the_type_is_a_content_edit()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var card = await api.CreateOneAsync("basic", new { front = CardsApi.Unique("Q"), back = "A" });
        await api.MarkReviewedAsync(card.CardId);

        var toReverse = await api.UpdateAsync(card.CardId, new { type = "basicReverse" });
        var toCloze = await api.UpdateAsync(card.CardId, new { type = "cloze", fields = new { text = CardsApi.Unique("{{c1::a}}") } });

        Assert.Empty(toReverse.ResetPrompts);
        Assert.Equal(2, Assert.Single(toReverse.CreatedPrompts).Ordinal);
        Assert.Equal(1, Assert.Single(toCloze.ResetPrompts).Ordinal);
        Assert.Equal(2, Assert.Single(toCloze.RemovedPrompts).Ordinal);
        Assert.Equal("cloze", (await api.GetAsync(card.CardId)).Type);
    }

    [Fact]
    public async Task An_edit_nobody_can_see_keeps_the_schedule_and_renews_the_HTML()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var front = CardsApi.Unique("Q");
        var card = await api.CreateOneAsync("basic", new { front, back = "*A*" });
        await api.MarkReviewedAsync(card.CardId);
        await api.ExecuteAsync("UPDATE learning.Prompts SET AnswerHtml = '<p>stale</p>' WHERE CardId = @card", ("@card", card.CardId!));

        var updated = await api.UpdateAsync(card.CardId, new { fields = new { front, back = "_A_" } });

        Assert.Empty(updated.ResetPrompts);
        var prompt = Assert.Single((await api.GetAsync(card.CardId)).Prompts);
        Assert.Equal(("review", 1, 3), (prompt.State, prompt.ContentVersion, prompt.Reps));
        Assert.Contains("<em>A</em>", prompt.Answer);
    }

    [Fact]
    public async Task Changing_the_deck_and_the_tags_never_restarts_a_prompt()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var card = await api.CreateOneAsync("basic", new { front = CardsApi.Unique("Q"), back = "A" }, "net", "dns");
        await api.MarkReviewedAsync(card.CardId);
        var deck = Guid.NewGuid();
        await api.ExecuteAsync(
            """
            INSERT learning.Decks (Id, UserId, Name, PresetId, IsDefault, CreatedAt)
            SELECT @deck, UserId, @name, PresetId, 0, CreatedAt FROM learning.Decks WHERE UserId = @user AND IsDefault = 1
            """,
            ("@deck", deck),
            ("@name", CardsApi.Unique("Deck")));

        var updated = await api.UpdateAsync(card.CardId, new { deckId = deck, tags = new[] { "dns", "port" } });

        Assert.Empty(updated.ResetPrompts);
        var after = await api.GetAsync(card.CardId);
        Assert.Equal(deck, after.DeckId);
        Assert.Equal(["dns", "port"], after.Tags);
        Assert.Equal(("review", 1), (after.Prompts[0].State, after.Prompts[0].ContentVersion));
    }

    [Fact]
    public async Task An_update_that_changes_nothing_leaves_no_trace()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var front = CardsApi.Unique("Q");
        var card = await api.CreateOneAsync("basic", new { front, back = "A" }, "net");
        var before = await api.GetAsync(card.CardId);

        var updated = await api.UpdateAsync(
            card.CardId, new { deckId = api.DeckId, type = "basic", fields = new { front, back = "A" }, tags = new[] { "NET" } });

        Assert.Equal(before.UpdatedAt, updated.UpdatedAt);
        Assert.Equal(before.UpdatedAt, (await api.GetAsync(card.CardId)).UpdatedAt);
        Assert.Equal(1, await api.CountEventsAsync(card.CardId, "learning.card-created"));
        Assert.Equal(0, await api.CountEventsAsync(card.CardId, "learning.card-updated"));
    }

    [Fact]
    public async Task A_card_changed_since_it_was_read_is_not_overwritten()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var front = CardsApi.Unique("Q");
        var card = await api.CreateOneAsync("basic", new { front, back = "A" });
        var read = await api.GetAsync(card.CardId);

        var first = await api.UpdateAsync(card.CardId, new { fields = new { front, back = "B" }, expectedUpdatedAt = read.UpdatedAt });
        var second = await api.PatchAsync(card.CardId, new { fields = new { front, back = "C" }, expectedUpdatedAt = read.UpdatedAt });

        await api.AssertRefusedAsync(second, HttpStatusCode.Conflict, "card.changed");
        var after = await api.GetAsync(card.CardId);
        Assert.Equal(("B", first.UpdatedAt, 2), (after.Fields.Back, after.UpdatedAt, after.Prompts[0].ContentVersion));
    }

    [Fact]
    public async Task Simultaneous_edits_are_saved_whole_or_refused()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var front = CardsApi.Unique("Q");
        var card = await api.CreateOneAsync("basic", new { front, back = "A" });

        var responses = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(number => api.PatchAsync(card.CardId, new { fields = new { front, back = $"B{number}" } })));

        Assert.All(responses, response => Assert.Contains(response.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));
        var saved = responses.Count(response => response.StatusCode == HttpStatusCode.OK);
        Assert.Equal(saved + 1, (await api.GetAsync(card.CardId)).Prompts[0].ContentVersion);
        Assert.Equal(saved, await api.CountAsync("ReviewEvents", "PromptId = @prompt AND Kind = 'Reset'", ("@prompt", card.Prompts![0].Id)));
        Assert.Equal(saved, await api.CountEventsAsync(card.CardId, "learning.card-updated"));
        Assert.Equal(saved + 1, (await api.AuditAsync(card.CardId, saved + 1)).Count);
    }

    [Fact]
    public async Task Simultaneous_edits_never_leave_prompts_that_do_not_match_the_card()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var suffix = CardsApi.Unique("");
        string[] texts = ["{{c1::a}} {{c2::b}}" + suffix, "{{c1::a}} b" + suffix, "a {{c2::b}} {{c3::c}}" + suffix];
        var card = await api.CreateOneAsync("cloze", new { text = texts[0] });

        for (var round = 0; round < 5; round++)
        {
            var responses = await Task.WhenAll(Enumerable.Range(0, 12)
                .Select(number => api.PatchAsync(card.CardId, new { fields = new { text = texts[number % texts.Length] } })));
            Assert.All(responses, response => Assert.Contains(response.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));

            var saved = await api.GetAsync(card.CardId);
            var expected = await api.PreviewAsync(new { type = "cloze", fields = saved.Fields });
            Assert.Equal(
                expected.Prompts.Select(prompt => (prompt.Ordinal, prompt.Question, prompt.Answer)),
                saved.Prompts.Select(prompt => (prompt.Ordinal, prompt.Question, prompt.Answer)));
        }
    }

    [Fact]
    public async Task A_blank_optional_field_is_the_same_as_a_missing_one()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var front = CardsApi.Unique("Q");
        var card = await api.CreateOneAsync("basic", new { front, back = "A" });
        var before = await api.GetAsync(card.CardId);

        var updated = await api.UpdateAsync(card.CardId, new { fields = new { front, back = "A", text = "", extra = " " } });

        Assert.Equal(before.UpdatedAt, updated.UpdatedAt);
        Assert.Null((await api.GetAsync(card.CardId)).Fields.Extra);
    }

    [Fact]
    public async Task An_edit_cannot_turn_a_card_into_a_duplicate()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var front = CardsApi.Unique("Q");
        await api.CreateOneAsync("basic", new { front, back = "A" });
        var other = await api.CreateOneAsync("basic", new { front = CardsApi.Unique("Q"), back = "A" });
        var reverse = await api.CreateOneAsync("basicReverse", new { front, back = "A" });
        var before = await api.GetAsync(other.CardId);

        await api.AssertRefusedAsync(
            await api.PatchAsync(other.CardId, new { fields = new { front = front.ToUpperInvariant(), back = "A" } }),
            HttpStatusCode.Conflict,
            "card.duplicate");
        await api.AssertRefusedAsync(await api.PatchAsync(reverse.CardId, new { type = "basic" }), HttpStatusCode.Conflict, "card.duplicate");

        Assert.Equal(before.UpdatedAt, (await api.GetAsync(other.CardId)).UpdatedAt);
    }

    [Fact]
    public async Task An_invalid_update_changes_nothing()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var card = await api.CreateOneAsync("basic", new { front = CardsApi.Unique("Q"), back = "A" });
        var before = await api.GetAsync(card.CardId);

        await api.AssertRefusedAsync(await api.PatchAsync(card.CardId, new { type = "cloze" }), HttpStatusCode.BadRequest, "card.front-not-used");
        await api.AssertRefusedAsync(await api.PatchAsync(card.CardId, new { type = "image" }), HttpStatusCode.BadRequest, "card.unknown-type");
        await api.AssertRefusedAsync(await api.PatchAsync(card.CardId, new { tags = new[] { "" } }), HttpStatusCode.BadRequest, "tag.empty-name");
        await api.AssertRefusedAsync(
            await api.PatchAsync(card.CardId, new { deckId = Guid.NewGuid(), tags = new[] { "x" } }), HttpStatusCode.BadRequest, "deck.unknown");

        var after = await api.GetAsync(card.CardId);
        Assert.Equal((before.Type, before.Fields, before.UpdatedAt), (after.Type, after.Fields, after.UpdatedAt));
        Assert.Empty(after.Tags);
    }

    private static Task<int> LowestPositionAsync(CardsApi api) => PositionAsync(api, "MIN");

    private static Task<int> HighestPositionAsync(CardsApi api) => PositionAsync(api, "MAX");

    private static Task<int> PositionAsync(CardsApi api, string function) => api.ScalarAsync<int>(
        $"""
        SELECT COALESCE({function}(p.NewPosition), 1) FROM learning.Prompts p JOIN learning.Cards c ON c.Id = p.CardId
        WHERE p.UserId = @user AND p.State = 'New' AND c.DeletedAt IS NULL
        """);
}
