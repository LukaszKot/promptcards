using System.Net;
using System.Net.Http.Json;

namespace PromptCards.IntegrationTests.Cards;

[Collection(ApiCollection.Name)]
public class CreateCardsTests(ApiFixture fixture)
{
    [Fact]
    public async Task Each_card_type_gets_its_prompts()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var front = CardsApi.Unique("Q");

        var results = await api.CreateAsync(
            api.Card("basic", new { front, back = "A" }),
            api.Card("basicReverse", new { front, back = "A" }),
            api.Card("basicOptionalReverse", new { front, back = "A" }),
            api.Card("basicOptionalReverse", new { front = front + "!", back = "A", addReverse = true }),
            api.Card("cloze", new { text = front + " {{c1::a}} {{c3::b}}" }));

        Assert.All(results, result => Assert.Equal("created", result.Status));
        Assert.Equal(
            [[1], [1, 2], [1], [1, 2], [1, 3]],
            results.Select(result => result.Prompts!.Select(prompt => prompt.Ordinal).ToArray()));
    }

    [Fact]
    public async Task A_created_card_comes_back_with_rendered_new_prompts()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var front = CardsApi.Unique("Q");

        var created = await api.CreateOneAsync("basic", new { front, back = "**A**", extra = "E" }, " net::dns ", "Port", "port");
        var card = await api.GetAsync(created.CardId);

        Assert.Equal(created.CardId, card.Id);
        Assert.Equal(api.DeckId, card.DeckId);
        Assert.Equal("basic", card.Type);
        Assert.Equal(new Fields(front, "**A**", null, "E"), card.Fields);
        Assert.Equal(["net::dns", "Port"], card.Tags);
        Assert.Equal("ui", card.Source);
        Assert.Equal(card.CreatedAt, card.UpdatedAt);
        var prompt = Assert.Single(card.Prompts);
        Assert.Equal(created.Prompts!.Single().Id, prompt.Id);
        Assert.Contains(front, prompt.Question);
        Assert.Contains("<strong>A</strong>", prompt.Answer);
        Assert.Equal(
            (1, 1, "new", null, 0, 0, 0, false, null, 0),
            (prompt.Ordinal, prompt.ContentVersion, prompt.State, prompt.DueAt, prompt.ScheduledDays, prompt.Reps, prompt.Lapses, prompt.Suspended, prompt.BuriedUntil, prompt.Flag));
    }

    [Fact]
    public async Task Cards_queue_up_in_order_and_a_card_s_prompts_share_a_position()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var before = await api.CreateOneAsync("basic", new { front = CardsApi.Unique("Q"), back = "A" });

        var results = await api.CreateAsync(
            api.Card("basicReverse", new { front = CardsApi.Unique("Q"), back = "A" }),
            api.Card("basic", new { front = CardsApi.Unique("Q"), back = "A" }));

        var last = await PositionAsync(api, before.Prompts![0]);
        Assert.Equal(last + 1, await PositionAsync(api, results[0].Prompts![0]));
        Assert.Equal(last + 1, await PositionAsync(api, results[0].Prompts![1]));
        Assert.Equal(last + 2, await PositionAsync(api, results[1].Prompts![0]));
    }

    [Fact]
    public async Task Each_card_in_a_batch_has_its_own_result()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var known = CardsApi.Unique("Known");
        var existing = await api.CreateOneAsync("basic", new { front = known, back = "A" });
        var front = CardsApi.Unique("Q");

        var results = await api.CreateAsync(
            api.Card("basic", new { front, back = "A" }),
            api.Card("basic", new { front = $"  {known.ToUpperInvariant()}\n", back = "B" }),
            api.Card("basic", new { front, back = "Same front in the same batch" }),
            api.Card("reverse", new { front = "Q", back = "A" }),
            api.Card("cloze", new { text = "no deletion" }),
            api.Card("basic", new { front = "Q" }),
            api.Card("basic", new { front = CardsApi.Unique("Q"), back = "A" }, " "),
            new { deckId = Guid.NewGuid(), type = "basic", fields = new { front = CardsApi.Unique("Q"), back = "A" } },
            new { type = "basic", fields = new { front = CardsApi.Unique("Q"), back = "A" } },
            api.Card("basic", new { front = CardsApi.Unique("Q"), back = new string('>', 5000) + "x" }));

        Assert.Equal(
            ["created", "duplicate", "duplicate", .. Enumerable.Repeat("invalid", 7)],
            results.Select(result => result.Status));
        Assert.Equal(existing.CardId, results[1].CardId);
        Assert.Equal(results[0].CardId, results[2].CardId);
        Assert.Equal(
            ["card.unknown-type", "cloze.no-deletion", "card.back-required", "tag.empty-name", "deck.unknown", "deck.empty-id", "markdown.too-deeply-nested"],
            results.Skip(3).Select(result => result.Error!.Code));
        Assert.Equal(1, await api.CountAsync("Cards", "JSON_VALUE(FieldsJson, '$.Front') = @front", ("@front", front)));
    }

    [Fact]
    public async Task A_batch_with_a_null_in_a_list_is_refused_and_saves_nothing()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var front = CardsApi.Unique("Q");
        var card = api.Card("basic", new { front, back = "A" });
        var cardWithNullTag = api.Card("basic", new { front = CardsApi.Unique("Q"), back = "A" }, "net", null!);

        var nullCard = await api.Client.PostAsJsonAsync("/api/cards", new { cards = new[] { card, null } }, TestContext.Current.CancellationToken);
        var nullTag = await api.Client.PostAsJsonAsync("/api/cards", new { cards = new[] { card, cardWithNullTag } }, TestContext.Current.CancellationToken);

        Assert.Equal([HttpStatusCode.BadRequest, HttpStatusCode.BadRequest], [nullCard.StatusCode, nullTag.StatusCode]);
        Assert.Equal(0, await api.CountAsync("Cards", "JSON_VALUE(FieldsJson, '$.Front') = @front", ("@front", front)));
    }

    [Fact]
    public async Task Simultaneous_creates_of_the_same_card_save_it_once()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var front = CardsApi.Unique("Q");
        var cards = new[] { api.Card("basic", new { front, back = "A" }) };

        var responses = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(_ => api.Client.PostAsJsonAsync("/api/cards", new { cards }, TestContext.Current.CancellationToken)));

        Assert.All(responses, response => Assert.Contains(response.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));
        Assert.Equal(1, await api.CountAsync("Cards", "JSON_VALUE(FieldsJson, '$.Front') = @front", ("@front", front)));
    }

    [Fact]
    public async Task Cards_of_another_type_or_user_or_in_Trash_are_not_duplicates()
    {
        using var annie = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        using var mary = await CardsApi.ForAsync(fixture, ApiFixture.Mary);
        var fields = new { front = CardsApi.Unique("Q"), back = "A" };
        var first = await annie.CreateOneAsync("basic", fields);

        await annie.CreateOneAsync("basicReverse", fields);
        await mary.CreateOneAsync("basic", fields);
        (await annie.Client.DeleteAsync($"/api/cards/{first.CardId}", TestContext.Current.CancellationToken)).EnsureSuccessStatusCode();
        await annie.CreateOneAsync("basic", fields);
    }

    [Fact]
    public async Task Another_user_s_deck_is_unknown()
    {
        using var annie = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        using var mary = await CardsApi.ForAsync(fixture, ApiFixture.Mary);

        var result = Assert.Single(await annie.CreateAsync(mary.Card("basic", new { front = "Q", back = "A" })));

        Assert.Equal("deck.unknown", result.Error!.Code);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public async Task A_batch_has_1_to_100_cards(int count)
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var cards = Enumerable.Range(0, count).Select(_ => api.Card("basic", new { front = CardsApi.Unique("Q"), back = "A" }));

        var response = await api.Client.PostAsJsonAsync("/api/cards", new { cards }, TestContext.Current.CancellationToken);

        await api.AssertRefusedAsync(response, HttpStatusCode.BadRequest, "cards.batch-size");
    }

    private static Task<int> PositionAsync(CardsApi api, CardsApi.PromptReference prompt) =>
        api.ScalarAsync<int>("SELECT NewPosition FROM learning.Prompts WHERE Id = @id", ("@id", prompt.Id));
}
