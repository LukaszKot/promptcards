using System.Net;
using System.Net.Http.Json;

namespace PromptCards.IntegrationTests.Cards;

[Collection(ApiCollection.Name)]
public class CheckDuplicateTests(ApiFixture fixture)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_first_field_is_compared_without_case_or_whitespace_and_without_the_other_fields()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var front = CardsApi.Unique("Capital of France");
        var card = await api.CreateOneAsync("basic", new { front, back = "Paris" });

        Assert.Equal(card.CardId, await CheckAsync(api, new { type = "basic", firstField = $"  {front.ToUpperInvariant().Replace(" ", "\n ")} " }));
        Assert.Null(await CheckAsync(api, new { type = "basic", firstField = CardsApi.Unique("Capital of France") }));
    }

    [Fact]
    public async Task A_cloze_text_without_a_deletion_can_be_checked()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var text = CardsApi.Unique("{{c1::Paris}}");
        var card = await api.CreateOneAsync("cloze", new { text });

        Assert.Equal(card.CardId, await CheckAsync(api, new { type = "cloze", firstField = text }));
        Assert.Null(await CheckAsync(api, new { type = "cloze", firstField = "Par" }));
    }

    [Fact]
    public async Task The_edited_card_other_types_and_Trash_do_not_count()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        var front = CardsApi.Unique("Q");
        var card = await api.CreateOneAsync("basic", new { front, back = "A" });

        Assert.Null(await CheckAsync(api, new { type = "basic", firstField = front, cardId = card.CardId }));
        Assert.Null(await CheckAsync(api, new { type = "basicReverse", firstField = front }));

        (await api.Client.DeleteAsync($"/api/cards/{card.CardId}", Cancellation)).EnsureSuccessStatusCode();

        Assert.Null(await CheckAsync(api, new { type = "basic", firstField = front }));
    }

    [Fact]
    public async Task Another_user_s_card_does_not_count()
    {
        using var annie = await CardsApi.ForAsync(fixture, ApiFixture.Annie);
        using var mary = await CardsApi.ForAsync(fixture, ApiFixture.Mary);
        var front = CardsApi.Unique("Q");
        await mary.CreateOneAsync("basic", new { front, back = "A" });

        Assert.Null(await CheckAsync(annie, new { type = "basic", firstField = front }));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task A_blank_field_has_no_duplicate(string? firstField)
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);

        Assert.Null(await CheckAsync(api, new { type = "basic", firstField }));
    }

    [Fact]
    public async Task An_unknown_type_is_refused()
    {
        using var api = await CardsApi.ForAsync(fixture, ApiFixture.Annie);

        await api.AssertRefusedAsync(
            await PostAsync(api, new { type = "essay", firstField = "Q" }), HttpStatusCode.BadRequest, "card.unknown-type");
    }

    private static Task<HttpResponseMessage> PostAsync(CardsApi api, object card) =>
        api.Client.PostAsJsonAsync("/api/cards/duplicate-check", card, Cancellation);

    private static async Task<Guid?> CheckAsync(CardsApi api, object card)
    {
        var response = await PostAsync(api, card);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<DuplicateCheck>(Cancellation))!.DuplicateOf;
    }

    private sealed record DuplicateCheck(Guid? DuplicateOf);
}
