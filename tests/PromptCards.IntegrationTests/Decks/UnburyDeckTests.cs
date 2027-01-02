using System.Net;

using PromptCards.IntegrationTests.Cards;

namespace PromptCards.IntegrationTests.Decks;

[Collection(ApiCollection.Name)]
public class UnburyDeckTests(ApiFixture fixture)
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    [Fact]
    public async Task Unburying_a_deck_releases_its_prompts_and_those_of_its_subdecks()
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Annie);
        var root = CardsApi.Unique("Root");
        var rootId = await api.CreateDeckAsync(root);
        var childId = await api.CreateDeckAsync($"{root}::Child");
        var otherId = await api.CreateDeckAsync(CardsApi.Unique("Other"));
        var (inRoot, inChild, inOther) = (
            await CreateBuriedAsync(api, rootId, Now.AddHours(1)),
            await CreateBuriedAsync(api, childId, Now.AddHours(1)),
            await CreateBuriedAsync(api, otherId, Now.AddHours(1)));
        var expired = await CreateBuriedAsync(api, rootId, Now.AddHours(-1));
        Assert.Equal(new Counts(1, 0, 0, 3, Buried: 2), (await api.GetDeckAsync(rootId)).Counts);
        Assert.Equal(new Counts(0, 0, 0, 1, Buried: 1), (await api.GetDeckAsync(childId)).Counts);

        await DecksApi.AssertNoContentAsync(api.UnburyDeckAsync(rootId));
        await DecksApi.AssertNoContentAsync(api.UnburyDeckAsync(rootId));

        Assert.Equal(new Counts(3, 0, 0, 3), (await api.GetDeckAsync(rootId)).Counts);
        Assert.Equal(new Counts(0, 0, 0, 1, Buried: 1), (await api.GetDeckAsync(otherId)).Counts);
        Assert.Equal(
            (1, 1, 0, 0),
            (await CountManualEventsAsync(api, inRoot),
                await CountManualEventsAsync(api, inChild),
                await CountManualEventsAsync(api, inOther),
                await CountManualEventsAsync(api, expired)));
    }

    [Fact]
    public async Task Another_users_deck_is_not_found()
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Annie);
        using var other = await DecksApi.ForAsync(fixture, ApiFixture.Mary);
        var deckId = await api.CreateDeckAsync(CardsApi.Unique("Deck"));
        await CreateBuriedAsync(api, deckId, Now.AddHours(1));

        await other.Cards.AssertRefusedAsync(await other.UnburyDeckAsync(deckId), HttpStatusCode.NotFound, "deck.not-found");

        Assert.Equal(1, (await api.GetDeckAsync(deckId)).Counts.Buried);
    }

    private static async Task<Guid> CreateBuriedAsync(DecksApi api, Guid deckId, DateTimeOffset until)
    {
        var card = await api.CreateCardAsync(deckId);
        await api.Cards.ExecuteAsync("UPDATE learning.Prompts SET BuriedUntil = @until WHERE CardId = @card", ("@card", card), ("@until", until));

        return card;
    }

    private static Task<int> CountManualEventsAsync(DecksApi api, Guid cardId) => api.Cards.CountAsync(
        "ReviewEvents", "Kind = 'Manual' AND PromptId IN (SELECT Id FROM learning.Prompts WHERE CardId = @card)", ("@card", cardId));
}
