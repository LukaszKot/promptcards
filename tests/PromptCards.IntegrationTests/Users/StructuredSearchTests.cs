using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using PromptCards.Learning.Application.Queries;
using PromptCards.Learning.Contracts;
using PromptCards.Learning.Infrastructure.Persistence;
using PromptCards.SharedKernel.Results;
using PromptCards.SharedKernel.Users;

namespace PromptCards.IntegrationTests.Users;

[Collection<IsolationCollection>]
public class StructuredSearchTests(IsolationFixture fixture)
{
    [Fact]
    public async Task Structured_filters_narrow_the_query()
    {
        var deckId = await DeckIdOfAsync(fixture.Ada);

        await AssertCountAsync(1, new SearchCardsQuery(DeckId: deckId, Tags: ["net"], Type: "basic", State: "review", AddedSince: TestRows.Now));
        await AssertCountAsync(1, new SearchCardsQuery("Q", DeckId: deckId));
        await AssertCountAsync(0, new SearchCardsQuery("missing", DeckId: deckId));
        await AssertCountAsync(0, new SearchCardsQuery(Tags: ["net", "other"]));
        await AssertCountAsync(0, new SearchCardsQuery(Type: "cloze"));
        await AssertCountAsync(0, new SearchCardsQuery(State: "new"));
        await AssertCountAsync(0, new SearchCardsQuery(AddedSince: TestRows.Now.AddTicks(1)));
    }

    [Fact]
    public async Task Invalid_structured_filters_are_refused()
    {
        var anotherUsersDeck = await DeckIdOfAsync(fixture.Grace);

        Assert.Equal("deck.unknown", (await SearchAsync(new SearchCardsQuery(DeckId: Guid.NewGuid()))).Error.Code);
        Assert.Equal("deck.unknown", (await SearchAsync(new SearchCardsQuery(DeckId: anotherUsersDeck))).Error.Code);
        Assert.Equal("tag.empty-name", (await SearchAsync(new SearchCardsQuery(Tags: [" "]))).Error.Code);
        Assert.Equal("search.too-many-tags", (await SearchAsync(new SearchCardsQuery(Tags: [.. Enumerable.Repeat("net", 6)]))).Error.Code);
        Assert.Equal("search.unknown-type", (await SearchAsync(new SearchCardsQuery(Type: "note"))).Error.Code);
        Assert.Equal("search.unknown-state", (await SearchAsync(new SearchCardsQuery(State: "old"))).Error.Code);
    }

    [Fact]
    public async Task The_largest_structured_search_still_runs()
    {
        var text = string.Join(' ', Enumerable.Repeat("-tag:other", 5).Concat(Enumerable.Repeat("rated:1", 5)));

        await AssertCountAsync(0, new SearchCardsQuery(text, Tags: [.. Enumerable.Repeat("net", 5)], State: "leech"));
    }

    private async Task AssertCountAsync(int expected, SearchCardsQuery query) =>
        Assert.Equal(expected, (await SearchAsync(query)).Value.Items.Count);

    private Task<Result<SearchCardsResult>> SearchAsync(SearchCardsQuery query) => fixture.AsUserAsync(fixture.Ada, async services =>
        await ActivatorUtilities.CreateInstance<SearchCardsHandler>(services).Handle(query, TestContext.Current.CancellationToken));

    private Task<Guid> DeckIdOfAsync(UserId user) => fixture.AsUserAsync(user, async services =>
        (await services.GetRequiredService<LearningDbContext>().Decks.SingleAsync(TestContext.Current.CancellationToken)).Id.Value);
}
