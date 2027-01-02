using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using PromptCards.Scheduling;

namespace PromptCards.IntegrationTests.Cards;

[Collection(ApiCollection.Name)]
public class SearchCardsTests(ApiFixture fixture)
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private static readonly StudyCalendar Utc = new(TimeZoneInfo.Utc);
    private static readonly DateTimeOffset Today = Utc.DayStart(Utc.StudyDay(Now));
    private static readonly DateTimeOffset Tomorrow = Today.AddDays(1);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Text_is_found_in_every_field_in_any_case()
    {
        using var api = await CreateAsync();
        await api.AddAsync("front", "basic", front: "Alpha beta");
        await api.AddAsync("back", "basic", back: "the ALPHA");
        await api.AddAsync("extra", "basic", extra: "alphabet");
        await api.AddAsync("cloze", "cloze", front: "alpha");
        await api.AddAsync("other", "basic", front: "beta alph");

        await api.AssertFoundAsync("alpha", "front", "back", "extra", "cloze");
        await api.AssertFoundAsync("alpha beta", "front");
        await api.AssertFoundAsync("\"alpha beta\"", "front");
        await api.AssertFoundAsync("\"beta alpha\"");
        await api.AssertFoundAsync("addReverse");
    }

    [Fact]
    public async Task Text_is_matched_literally_and_in_long_fields()
    {
        using var api = await CreateAsync();
        await api.AddAsync("percent", "basic", back: "100% sure");
        await api.AddAsync("underscore", "basic", back: "snake_case");
        await api.AddAsync("bracket", "basic", back: "a[0]");
        await api.AddAsync("quote", "basic", back: "say \"hi\" \\ now");
        await api.AddAsync("polish", "basic", back: "Zażółć gęślą jaźń");
        await api.AddAsync("long", "basic", back: new string('x', 20_000) + " needle");

        await api.AssertFoundAsync("100%", "percent");
        await api.AssertFoundAsync("0%s");
        await api.AssertFoundAsync("e_c", "underscore");
        await api.AssertFoundAsync("a[0]", "bracket");
        await api.AssertFoundAsync(@"""\""hi\"" \\""", "quote");
        await api.AssertFoundAsync("ZAŻÓŁĆ", "polish");
        await api.AssertFoundAsync("needle", "long");
    }

    [Fact]
    public async Task An_edited_card_is_found_by_its_new_text()
    {
        using var api = await CreateAsync();
        var card = await api.AddAsync("card", "basic", back: "before");

        await api.Cards.UpdateAsync(card, new { fields = new { front = CardsApi.Unique("Q"), back = "after" } });

        await api.AssertFoundAsync("after", "card");
        await api.AssertFoundAsync("before");
    }

    [Fact]
    public async Task A_deck_includes_its_subdecks()
    {
        using var api = await CreateAsync();
        var child = await api.Decks.CreateDeckAsync($"{api.Deck}::Child deck");
        var grandchild = await api.Decks.CreateDeckAsync($"{api.Deck}::Child deck::Leaf");
        await api.AddAsync("top");
        await api.AddAsync("child", "basic", deckId: child);
        await api.AddAsync("leaf", "basic", deckId: grandchild);

        await api.AssertFoundAsync($"deck:\"{api.Deck}\"", "top", "child", "leaf");
        await api.AssertFoundAsync($"deck:\"{api.Deck.ToUpperInvariant()}::child DECK\"", "child", "leaf");
        await api.AssertFoundAsync($"deck:\"{api.Deck}::Child deck::Leaf\"", "leaf");
        await api.AssertFoundAsync("deck:\"Child deck\"");
        await api.AssertFoundAsync($"-deck:\"{api.Deck}::Child deck\"", "top");
    }

    [Fact]
    public async Task A_tag_includes_its_subtags()
    {
        using var api = await CreateAsync();
        await api.AddTaggedAsync("net", "net");
        await api.AddTaggedAsync("dns", "other", "Net::DNS");
        await api.AddTaggedAsync("network", "network");
        await api.AddAsync("none");

        await api.AssertFoundAsync("tag:net", "net", "dns");
        await api.AssertFoundAsync("tag:NET::dns", "dns");
        await api.AssertFoundAsync("tag:dns");
        await api.AssertFoundAsync("-tag:net", "network", "none");
        await api.AssertFoundAsync("-tag:missing", "net", "dns", "network", "none");
    }

    [Fact]
    public async Task Types_and_flags_are_matched()
    {
        using var api = await CreateAsync();
        var basic = await api.AddAsync("basic");
        await api.AddAsync("reverse", "basicReverse");
        await api.AddAsync("cloze", "cloze");
        await api.SetPromptAsync(basic, "Flag = 3");

        await api.AssertFoundAsync("type:basic", "basic");
        await api.AssertFoundAsync("type:basicReverse or type:cloze", "reverse", "cloze");
        await api.AssertFoundAsync("flag:3", "basic");
        await api.AssertFoundAsync("flag:0", "reverse", "cloze");
    }

    [Fact]
    public async Task States_are_matched()
    {
        using var api = await CreateAsync();
        await api.AddAsync("new");
        await api.ScheduleAsync(await api.AddAsync("learning"), "Learning", Now);
        await api.ScheduleAsync(await api.AddAsync("relearning"), "Relearning", Tomorrow);
        await api.ScheduleAsync(await api.AddAsync("due"), "Review", Tomorrow.AddSeconds(-1));
        await api.ScheduleAsync(await api.AddAsync("later"), "Review", Tomorrow);
        var suspended = await api.AddAsync("suspended");
        await api.ScheduleAsync(suspended, "Review", Today);
        await api.SetPromptAsync(suspended, "Suspended = 1");
        var buried = await api.AddAsync("buried");
        await api.ScheduleAsync(buried, "Review", Today);
        await api.SetPromptAsync(buried, "BuriedUntil = @until", 1, ("@until", Now.AddHours(1)));
        var unburied = await api.AddAsync("unburied");
        await api.ScheduleAsync(unburied, "Review", Today);
        await api.SetPromptAsync(unburied, "BuriedUntil = @until", 1, ("@until", Now.AddHours(-1)));
        await api.AddTaggedAsync("leech", "Leech");

        await api.AssertFoundAsync("is:new", "new", "leech");
        await api.AssertFoundAsync("is:learn", "learning", "relearning");
        await api.AssertFoundAsync("is:review", "due", "later", "suspended", "buried", "unburied");
        await api.AssertFoundAsync("is:due", "learning", "due", "unburied");
        await api.AssertFoundAsync("is:suspended", "suspended");
        await api.AssertFoundAsync("is:buried", "buried");
        await api.AssertFoundAsync("is:leech", "leech");
    }

    [Fact]
    public async Task Numbers_are_compared_and_a_missing_one_never_matches()
    {
        using var api = await CreateAsync();
        await api.AddAsync("new");
        var low = await api.AddAsync("low");
        await api.ScheduleAsync(low, "Review", Now);
        await api.SetPromptAsync(low, "ScheduledDays = 5, Lapses = 1, Reps = 2, Stability = 4.5, Difficulty = 3");
        var high = await api.AddAsync("high");
        await api.ScheduleAsync(high, "Review", Now);
        await api.SetPromptAsync(high, "ScheduledDays = 50, Lapses = 9, Reps = 20, Stability = 60, Difficulty = 8.5");

        await api.AssertFoundAsync("prop:ivl>=5", "low", "high");
        await api.AssertFoundAsync("prop:ivl=50", "high");
        await api.AssertFoundAsync("prop:lapses>1", "high");
        await api.AssertFoundAsync("prop:lapses!=9", "new", "low");
        await api.AssertFoundAsync("prop:reps<=2", "new", "low");
        await api.AssertFoundAsync("prop:s<4.6", "low");
        await api.AssertFoundAsync("prop:s!=60", "low");
        await api.AssertFoundAsync("prop:d=8.5", "high");
        await api.AssertFoundAsync("-prop:d=8.5", "new", "low");
        await api.AssertFoundAsync("-prop:s>10", "new", "low");
        await api.AssertFoundAsync("-prop:r>0", "new");
    }

    [Fact]
    public async Task Due_days_are_study_days_from_today()
    {
        using var api = await CreateAsync();
        await api.AddAsync("new");
        await api.ScheduleAsync(await api.AddAsync("overdue"), "Review", Today.AddTicks(-1));
        await api.ScheduleAsync(await api.AddAsync("today"), "Review", Today);
        await api.ScheduleAsync(await api.AddAsync("tomorrow"), "Review", Tomorrow);

        await api.AssertFoundAsync("prop:due=-1", "overdue");
        await api.AssertFoundAsync("prop:due=0", "today");
        await api.AssertFoundAsync("prop:due!=0", "overdue", "tomorrow");
        await api.AssertFoundAsync("prop:due<0", "overdue");
        await api.AssertFoundAsync("prop:due<=0", "overdue", "today");
        await api.AssertFoundAsync("prop:due>0", "tomorrow");
        await api.AssertFoundAsync("prop:due>=0", "today", "tomorrow");
        await api.AssertFoundAsync("-prop:due<=0", "new", "tomorrow");
        await api.AssertFoundAsync("prop:due>-36500 prop:due<36500", "overdue", "today", "tomorrow");
    }

    [Fact]
    public async Task Added_edited_and_rated_count_back_from_today()
    {
        using var api = await CreateAsync();
        await api.AddAsync("today");
        var yesterday = await api.AddAsync("yesterday");
        await api.SetCardAsync(yesterday, "CreatedAt = @at, UpdatedAt = @at", ("@at", Today.AddTicks(-1)));
        var edited = await api.AddAsync("edited");
        await api.SetCardAsync(edited, "CreatedAt = @at", ("@at", Today.AddDays(-30)));
        await RateAsync(api, yesterday, "Review", "Again", Today);
        await RateAsync(api, edited, "Learn", "Good", Today.AddTicks(-1));
        await RateAsync(api, edited, "Stale", "Easy", Today);

        await api.AssertFoundAsync("added:1", "today");
        await api.AssertFoundAsync("added:2", "today", "yesterday");
        await api.AssertFoundAsync("edited:1", "today", "edited");
        await api.AssertFoundAsync("rated:1", "yesterday");
        await api.AssertFoundAsync("rated:2", "yesterday", "edited");
        await api.AssertFoundAsync("rated:2:3", "edited");
        await api.AssertFoundAsync("rated:2:4");
        await api.AssertFoundAsync("-rated:1", "today", "edited");
        await api.AssertFoundAsync("added:36500", "today", "yesterday", "edited");
    }

    [Fact]
    public async Task Days_start_at_the_user_s_day_start_in_their_time_zone()
    {
        const string zone = "Pacific/Kiritimati";
        using var api = await CreateAsync();
        var calendar = new StudyCalendar(TimeZoneInfo.FindSystemTimeZoneById(zone));
        var start = calendar.DayStart(calendar.StudyDay(Now));
        var (before, after) = (await api.AddAsync("before"), await api.AddAsync("after"));
        await api.SetCardAsync(before, "CreatedAt = @at", ("@at", start.AddTicks(-1)));
        await api.SetCardAsync(after, "CreatedAt = @at", ("@at", start));

        await SetTimeZoneAsync(api, zone);
        var found = (await api.SearchAsync("added:1")).Items.Select(api.NameOf).ToList();
        await SetTimeZoneAsync(api, "UTC");

        Assert.Equal(["after"], found);
    }

    [Fact]
    public async Task Filters_are_combined()
    {
        using var api = await CreateAsync();
        await api.ScheduleAsync(await api.AddTaggedAsync("due x", "x"), "Review", Today);
        await api.ScheduleAsync(await api.AddTaggedAsync("due y", "y"), "Review", Today);
        await api.AddTaggedAsync("new x", "x");
        await api.AddTaggedAsync("new y", "y");

        await api.AssertFoundAsync("is:due tag:x", "due x");
        await api.AssertFoundAsync("is:due or tag:x", "due x", "due y", "new x");
        await api.AssertFoundAsync("-(is:due or tag:x)", "new y");
        await api.AssertFoundAsync("is:due -tag:x or is:new tag:x", "due y", "new x");
        await api.AssertFoundAsync("(is:due or is:new) -tag:y", "due x", "new x");
    }

    [Fact]
    public async Task One_prompt_has_to_match_the_whole_query()
    {
        using var api = await CreateAsync();
        var card = await api.AddAsync("card", "basicReverse");
        await api.ScheduleAsync(card, "Review", Today, ordinal: 2);
        await api.SetPromptAsync(card, "Suspended = 1", ordinal: 1);

        await api.AssertFoundAsync("is:new is:suspended", "card");
        await api.AssertFoundAsync("is:review is:suspended");
        await api.AssertFoundAsync("-is:suspended", "card");

        Assert.Equal([1, 2], Assert.Single((await api.SearchAsync("is:review")).Items).Prompts.Select(prompt => prompt.Ordinal));
        var found = Assert.Single((await api.SearchAsync("is:review", "&mode=prompts")).Items);
        Assert.Equal(2, Assert.Single(found.Prompts).Ordinal);
        Assert.Equal(2, (await api.SearchAsync("type:basicReverse", "&mode=prompts")).Items.Count);
    }

    [Fact]
    public async Task A_result_describes_the_card_and_its_prompts()
    {
        using var api = await CreateAsync();
        var id = await api.AddAsync("card", "basic", back: "B", extra: "E", tags: ["b", "a"]);
        var reviewedAt = Today.AddDays(-7).AddHours(3);
        await api.ScheduleAsync(id, "Review", Tomorrow, reviewedAt);
        await api.SetPromptAsync(id, "Flag = 2, Lapses = 1");
        var card = await api.Cards.GetAsync(id);

        var found = Assert.Single((await api.SearchAsync("tag:a")).Items);

        Assert.Equal((card.Id, card.DeckId, card.Type, card.CreatedAt, card.UpdatedAt), (found.Id, found.DeckId, found.Type, found.CreatedAt, found.UpdatedAt));
        Assert.Equal((card.Fields.Front, "B", "E"), (found.Fields.Front, found.Fields.Back, found.Fields.Extra));
        Assert.Equal(["a", "b"], found.Tags);
        var prompt = Assert.Single(found.Prompts);
        Assert.Equal((card.Prompts[0].Id, "review", Tomorrow, 10, 3, 1), (prompt.Id, prompt.State, prompt.DueAt, prompt.ScheduledDays, prompt.Reps, prompt.Lapses));
        Assert.Equal((10, 5, 2, false, null), (prompt.Stability, prompt.Difficulty, prompt.Flag, prompt.Suspended, prompt.BuriedUntil));
        Assert.Equal(Fsrs6.Retrievability(7, 10), prompt.Retrievability!.Value, 12);
    }

    [Fact]
    public async Task The_database_and_the_result_agree_on_retrievability()
    {
        using var api = await CreateAsync();
        var reviews = new[] { Now, Today, Today.AddTicks(-1), Today.AddMilliseconds(500), Today.AddDays(-20), Today.AddDays(-400) };
        foreach (var (index, reviewedAt) in reviews.Index())
        {
            await api.ScheduleAsync(await api.AddAsync($"{index}"), "Review", Now, reviewedAt);
        }

        foreach (var item in (await api.SearchAsync("is:review")).Items)
        {
            var expected = Fsrs6.Retrievability(Utc.StudyDay(Now).DayNumber - Utc.StudyDay(reviews[int.Parse(api.NameOf(item))]).DayNumber, 10);
            Assert.Equal(expected, item.Prompts[0].Retrievability!.Value, 12);
            var (below, above) = ((expected - 1e-6).ToString("F9"), (expected + 1e-6).ToString("F9"));
            Assert.Contains(item.Id, (await api.SearchAsync($"prop:r>{below} prop:r<{above}")).Items.Select(found => found.Id));
        }
    }

    [Theory]
    [InlineData("created", "a,b,c,d,e")]
    [InlineData("updated", "e,d,c,b,a")]
    [InlineData("due", "c,b,d,a,e")]
    [InlineData("interval", "a,e,b,c,d")]
    [InlineData("lapses", "a,e,d,c,b")]
    [InlineData("stability", "d,b,c,a,e")]
    [InlineData("difficulty", "b,d,c,a,e")]
    [InlineData("retrievability", "d,b,c,a,e")]
    public async Task Results_are_sorted_and_paged_without_gaps(string sort, string ascending)
    {
        using var api = await CreateAsync();
        var ids = new Dictionary<string, Guid>();
        foreach (var (index, name) in new[] { "a", "b", "c", "d", "e" }.Index())
        {
            ids[name] = await api.AddAsync(name);
            await api.SetCardAsync(
                ids[name], "CreatedAt = @created, UpdatedAt = @updated", ("@created", Today.AddTicks(index - 9)), ("@updated", Today.AddTicks(-index)));
        }

        foreach (var (name, due, interval, lapses, stability, difficulty) in new[] { ("b", 2, 1, 9, 2.5, 1.5), ("c", 1, 2, 8, 3.5, 3.5), ("d", 3, 3, 7, 1.5, 2.5) })
        {
            await api.ScheduleAsync(ids[name], "Review", Today.AddDays(due), Today.AddDays(-5));
            await api.SetPromptAsync(
                ids[name],
                "ScheduledDays = @interval, Lapses = @lapses, Stability = @stability, Difficulty = @difficulty",
                1,
                ("@interval", interval),
                ("@lapses", lapses),
                ("@stability", stability),
                ("@difficulty", difficulty));
        }

        var expected = ascending.Split(',');
        var hasMissing = sort is "due" or "stability" or "difficulty" or "retrievability";
        foreach (var mode in new[] { "cards", "prompts" })
        {
            var suffix = mode == "prompts" ? "1" : "";
            var up = await api.ReadAllPagesAsync($"&mode={mode}&sort={sort}&direction=asc", 2);
            var down = await api.ReadAllPagesAsync($"&mode={mode}&sort={sort}", 2);

            AssertOrder(up, expected, suffix);
            AssertOrder(down, hasMissing ? [.. expected[..3].Reverse(), "a", "e"] : [.. expected.Reverse()], suffix);
        }

        void AssertOrder(IReadOnlyList<string> actual, string[] order, string suffix)
        {
            Assert.Equal(order.Select(HideTied), actual.Select(name => HideTied(name[..^suffix.Length])));
            Assert.Distinct(actual);
        }

        string HideTied(string name) => sort is not ("created" or "updated") && name is ("a" or "e") ? "a or e" : name;
    }

    [Fact]
    public async Task A_card_is_sorted_by_its_lowest_or_highest_matching_prompt()
    {
        using var api = await CreateAsync();
        var (wide, middle) = (await api.AddAsync("wide", "basicReverse"), await api.AddAsync("middle"));
        await api.ScheduleAsync(wide, "Review", Today.AddDays(1), ordinal: 1);
        await api.ScheduleAsync(wide, "Review", Today.AddDays(9), ordinal: 2);
        await api.ScheduleAsync(middle, "Review", Today.AddDays(5));

        Assert.Equal(["wide", "middle"], await api.ReadAllPagesAsync("&sort=due&direction=asc", 1));
        Assert.Equal(["wide", "middle"], await api.ReadAllPagesAsync("&sort=due&direction=desc", 1));
        Assert.Equal(["wide1", "middle1", "wide2"], await api.ReadAllPagesAsync("&mode=prompts&sort=due&direction=asc", 1));
        var matching = await api.SearchAsync("prop:due<9", "&sort=due&direction=desc");
        Assert.Equal(["middle", "wide"], matching.Items.Select(api.NameOf));
    }

    [Fact]
    public async Task The_longest_queries_still_run()
    {
        using var api = await CreateAsync();
        var id = await api.AddAsync("card", "basic", back: "x");
        var rated = string.Join(' ', Enumerable.Repeat("rated:1:3", 5));
        string[] queries =
        [
            .. new[] { "x", "is:due", "is:leech", "prop:r>0", "prop:due!=1", "tag:y", "deck:y" }
                .SelectMany(term => new[] { string.Join(' ', Enumerable.Repeat(term, 5)), string.Join(" or ", Enumerable.Repeat(term, 5)) })
                .SelectMany(terms => new[] { $"{terms} {rated}", $"{terms} or {rated}" }),
            new string('-', 999) + "x",
            new string('(', 499) + "x" + new string(')', 499),
            string.Concat(Enumerable.Repeat("-(x ", 9)) + "x" + new string(')', 9),
        ];

        foreach (var query in queries)
        {
            var response = await api.GetAsync(query);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{query[..40]}: {response.StatusCode}");
        }

        Assert.Equal(id, (await api.Cards.GetAsync(id)).Id);
    }

    [Fact]
    public async Task Cards_in_Trash_and_other_users_cards_are_not_found()
    {
        using var api = await CreateAsync();
        using var other = await CardsApi.ForAsync(fixture, ApiFixture.Mary);
        var marker = Guid.NewGuid().ToString("N");
        var deleted = await api.AddAsync("deleted", "basic", back: marker);
        await other.CreateOneAsync("basic", new { front = CardsApi.Unique("Q"), back = marker });
        (await api.Decks.Client.DeleteAsync($"/api/cards/{deleted}", Cancellation)).EnsureSuccessStatusCode();

        var body = await (await api.GetAsync(marker)).Content.ReadFromJsonAsync<JsonElement>(Cancellation);

        Assert.Equal(0, body.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task A_search_without_a_query_finds_the_latest_cards()
    {
        using var api = await CreateAsync();
        var id = await api.AddAsync("latest");

        var body = await api.Decks.Client.GetFromJsonAsync<JsonElement>("/api/cards?limit=1", Cancellation);

        Assert.Equal(id, Assert.Single(body.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task An_invalid_query_is_refused_with_its_position()
    {
        using var api = await CreateAsync();

        var response = await api.GetAsync("dns dekc:x");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal("search.invalid-query", problem.GetProperty("code").GetString());
        Assert.Equal(4, problem.GetProperty("position").GetInt32());
        Assert.Contains("'dekc:' isn't a filter", problem.GetProperty("detail").GetString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("&mode=notes", "search.unknown-mode")]
    [InlineData("&sort=name", "search.unknown-sort")]
    [InlineData("&direction=up", "search.unknown-direction")]
    [InlineData("&limit=0", "search.limit-out-of-range")]
    [InlineData("&limit=101", "search.limit-out-of-range")]
    [InlineData("&cursor=x", "search.invalid-cursor")]
    [InlineData("&cursor=!!", "search.invalid-cursor")]
    [InlineData("&cursor=e30", "search.invalid-cursor")]
    [InlineData("&cursor=bnVsbA", "search.invalid-cursor")]
    public async Task Invalid_options_are_refused(string options, string code)
    {
        using var api = await CreateAsync();

        await api.Cards.AssertRefusedAsync(await api.GetAsync("", options), HttpStatusCode.BadRequest, code);
    }

    [Fact]
    public async Task A_cursor_only_works_for_the_same_order_and_mode()
    {
        using var api = await CreateAsync();
        await api.AddAsync("a");
        await api.AddAsync("b");
        var cursor = (await api.SearchAsync("type:basic", "&limit=1")).NextCursor;

        foreach (var options in new[] { "&sort=due", "&direction=asc", "&mode=prompts" })
        {
            var response = await api.GetAsync("", $"{options}&cursor={cursor}");
            await api.Cards.AssertRefusedAsync(response, HttpStatusCode.BadRequest, "search.invalid-cursor");
        }
    }

    private static async Task SetTimeZoneAsync(SearchApi api, string timeZone) =>
        (await api.Decks.Client.PatchAsJsonAsync("/api/me", new { timeZone }, Cancellation)).EnsureSuccessStatusCode();

    private static Task RateAsync(SearchApi api, Guid cardId, string kind, string rating, DateTimeOffset at) => api.Cards.ExecuteAsync(
        """
        INSERT learning.ReviewEvents (Id, UserId, PromptId, ContentVersion, Kind, Rating, AnsweredAt, ReceivedAt)
        SELECT NEWID(), UserId, Id, ContentVersion, @kind, @rating, @at, @at FROM learning.Prompts WHERE UserId = @user AND CardId = @card
        """,
        ("@card", cardId),
        ("@kind", kind),
        ("@rating", rating),
        ("@at", at));

    private Task<SearchApi> CreateAsync() => SearchApi.ForAsync(fixture, ApiFixture.Shafi);
}
