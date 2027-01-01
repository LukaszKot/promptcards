using System.Net;

namespace PromptCards.IntegrationTests.Cards;

[Collection(ApiCollection.Name)]
public class PreviewCardTests(ApiFixture fixture)
{
    [Fact]
    public async Task A_new_card_is_rendered_without_being_saved()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var front = CardsApi.Unique("Q");

        var preview = await api.PreviewAsync(new { type = "basicReverse", fields = new { front, back = "**A**" } });

        Assert.Equal([(1, "created"), (2, "created")], preview.Prompts.Select(prompt => (prompt.Ordinal, prompt.Change)));
        Assert.Contains(front, preview.Prompts[0].Question);
        Assert.Contains("<strong>A</strong>", preview.Prompts[0].Answer);
        Assert.Empty(preview.RemovedOrdinals);
        Assert.Null(preview.DuplicateOf);
        Assert.Equal(0, await api.CountAsync("Cards", "JSON_VALUE(FieldsJson, '$.Front') = @front", ("@front", front)));
    }

    [Fact]
    public async Task The_preview_of_an_edit_matches_what_saving_it_does()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var suffix = CardsApi.Unique("");
        var card = await api.CreateOneAsync("cloze", new { text = "{{c1::a}} {{c2::b}} {{c3::c}}" + suffix });
        var before = await api.GetAsync(card.CardId);
        var fields = new { text = "{{c1::a}} {{c2::b}} c {{c4::d}}" + suffix };

        var preview = await api.PreviewAsync(new { cardId = card.CardId, type = "cloze", fields });

        Assert.Equal([(1, "reset"), (2, "reset"), (4, "created")], preview.Prompts.Select(prompt => (prompt.Ordinal, prompt.Change)));
        Assert.Equal([3], preview.RemovedOrdinals);
        Assert.Equal(before.UpdatedAt, (await api.GetAsync(card.CardId)).UpdatedAt);

        var updated = await api.UpdateAsync(card.CardId, new { fields });

        Assert.Equal([1, 2], updated.ResetPrompts.Select(prompt => prompt.Ordinal));
        Assert.Equal([4], updated.CreatedPrompts.Select(prompt => prompt.Ordinal));
        Assert.Equal([3], updated.RemovedPrompts.Select(prompt => prompt.Ordinal));
        Assert.Equal(
            preview.Prompts.Select(prompt => (prompt.Ordinal, prompt.Question, prompt.Answer)),
            (await api.GetAsync(card.CardId)).Prompts.Select(prompt => (prompt.Ordinal, prompt.Question, prompt.Answer)));
    }

    [Fact]
    public async Task An_edit_nobody_can_see_is_unchanged()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var front = CardsApi.Unique("Q");
        var card = await api.CreateOneAsync("basic", new { front, back = "*A*" });

        var preview = await api.PreviewAsync(new { cardId = card.CardId, type = "basic", fields = new { front, back = "_A_" } });

        Assert.Equal("unchanged", Assert.Single(preview.Prompts).Change);
    }

    [Fact]
    public async Task Another_card_with_the_same_first_field_is_reported()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var front = CardsApi.Unique("Q");
        var card = await api.CreateOneAsync("basic", new { front, back = "A" });
        var other = await api.CreateOneAsync("basic", new { front = CardsApi.Unique("Q"), back = "A" });
        var fields = new { front = front.ToUpperInvariant(), back = "B" };

        Assert.Equal(card.CardId, (await api.PreviewAsync(new { type = "basic", fields })).DuplicateOf);
        Assert.Equal(card.CardId, (await api.PreviewAsync(new { cardId = other.CardId, type = "basic", fields })).DuplicateOf);
        Assert.Null((await api.PreviewAsync(new { cardId = card.CardId, type = "basic", fields })).DuplicateOf);
    }

    [Fact]
    public async Task Invalid_content_is_refused()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);

        await api.AssertRefusedAsync(
            await api.PostPreviewAsync(new { type = "cloze", fields = new { text = "none" } }), HttpStatusCode.BadRequest, "cloze.no-deletion");
    }
}
