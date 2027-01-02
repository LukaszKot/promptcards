using PromptCards.Learning.Domain.ValueObjects;

namespace PromptCards.Learning.UnitTests;

public class SearchQueryTests
{
    [Theory]
    [InlineData("dns", "text(dns)")]
    [InlineData("don't-stop", "text(don't-stop)")]
    [InlineData("\"what is dns\"", "text(what is dns)")]
    [InlineData("\"deck:x (1)\"", "text(deck:x (1))")]
    [InlineData(@"""a \""b\"" \\ \c""", @"text(a ""b"" \ \c)")]
    [InlineData("::", "text(::)")]
    [InlineData("deck:Net", "deck(Net)")]
    [InlineData("deck:A::B", "deck(A::B)")]
    [InlineData("deck:\"My deck::Sub deck\"", "deck(My deck::Sub deck)")]
    [InlineData("DECK:x", "deck(x)")]
    [InlineData("tag:net::dns", "tag(net::dns)")]
    [InlineData("tag:\"two words\"", "tag(two words)")]
    [InlineData("type:basic", "type(Basic)")]
    [InlineData("type:basicReverse", "type(BasicReverse)")]
    [InlineData("type:BASICOPTIONALREVERSE", "type(BasicOptionalReverse)")]
    [InlineData("type:cloze", "type(Cloze)")]
    [InlineData("is:new", "is(New)")]
    [InlineData("is:learn", "is(Learn)")]
    [InlineData("is:review", "is(Review)")]
    [InlineData("is:due", "is(Due)")]
    [InlineData("is:suspended", "is(Suspended)")]
    [InlineData("is:buried", "is(Buried)")]
    [InlineData("is:leech", "is(Leech)")]
    [InlineData("flag:0", "flag(0)")]
    [InlineData("flag:7", "flag(7)")]
    [InlineData("prop:ivl=10", "Interval Equal 10")]
    [InlineData("prop:lapses!=2", "Lapses NotEqual 2")]
    [InlineData("prop:reps<3", "Reps Less 3")]
    [InlineData("prop:s<=12.5", "Stability AtMost 12.5")]
    [InlineData("prop:d>7.25", "Difficulty Greater 7.25")]
    [InlineData("prop:r>=0.9", "Retrievability AtLeast 0.9")]
    [InlineData("prop:due=-1", "due Equal -1")]
    [InlineData("prop:due<=7", "due AtMost 7")]
    [InlineData("added:1", "added(1)")]
    [InlineData("edited:7", "edited(7)")]
    [InlineData("rated:30", "rated(30)")]
    [InlineData("rated:7:1", "rated(7 Again)")]
    [InlineData("rated:7:4", "rated(7 Easy)")]
    public void Each_filter_is_read(string query, string expected) => Assert.Equal(expected, Describe(Parse(query), text => $"text({text})"));

    [Theory]
    [InlineData("a b", "(a & b)")]
    [InlineData("a or b", "(a | b)")]
    [InlineData("a OR b", "(a | b)")]
    [InlineData("a \"or\" b", "(a & or & b)")]
    [InlineData("a order b", "(a & order & b)")]
    [InlineData("a b or c d", "((a & b) | (c & d))")]
    [InlineData("a (b or c) d", "(a & (b | c) & d)")]
    [InlineData("-a b", "(!a & b)")]
    [InlineData("-(a or b) c", "(!(a | b) & c)")]
    [InlineData("-\"a b\"", "!a b")]
    [InlineData("--a", "a")]
    [InlineData("-(-(-a))", "!a")]
    [InlineData("a or b or c", "(a | b | c)")]
    [InlineData("((a))", "a")]
    [InlineData("(a)(b)", "(a & b)")]
    [InlineData("a\"b\"", "(a & b)")]
    [InlineData("  a \n\t b  ", "(a & b)")]
    [InlineData("-(a -(b or -c))", "!(a & !(b | !c))")]
    public void Terms_are_combined(string query, string expected) => Assert.Equal(expected, Describe(Parse(query), text => text));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \n ")]
    public void An_empty_query_matches_everything(string? query) =>
        Assert.Empty(Assert.IsType<SearchFilter.All>(Parse(query)).Filters);

    [Theory]
    [InlineData("a dekc:x", 2, "'dekc:' isn't a filter")]
    [InlineData("10:30", 0, "put it in quotes")]
    [InlineData("a \"b", 2, "quote isn't closed")]
    [InlineData("deck:\"b", 5, "quote isn't closed")]
    [InlineData("\"\"", 0, "nothing between the quotes")]
    [InlineData("a (b", 2, "isn't closed")]
    [InlineData("a) b", 1, "no opening one")]
    [InlineData("a ()", 2, "nothing to search for")]
    [InlineData("a or", 2, "both sides")]
    [InlineData("or a", 0, "both sides")]
    [InlineData("a or or b", 2, "both sides")]
    [InlineData("(a or) b", 3, "both sides")]
    [InlineData("a -", 2, "right after it")]
    [InlineData("a - b", 2, "right after it")]
    [InlineData("(-)", 1, "right after it")]
    [InlineData("deck:", 5, "can't be empty")]
    [InlineData("deck:A::", 5, "can't be empty")]
    [InlineData("tag:", 4, "can't be empty")]
    [InlineData("a type:note", 7, "basic, basicReverse, basicOptionalReverse, cloze")]
    [InlineData("type:0", 5, "basic")]
    [InlineData("is:old", 3, "new, learn, review, due, suspended, buried, leech")]
    [InlineData("flag:8", 5, "between 0 and 7")]
    [InlineData("flag:red", 5, "between 0 and 7")]
    [InlineData("prop:ease>1", 5, "due, ivl, lapses, reps, s, d, r")]
    [InlineData("prop:ivl", 5, "such as prop:ivl>=10")]
    [InlineData("prop:ivl>", 5, "such as prop:ivl>=10")]
    [InlineData("prop:ivl>x", 5, "isn't a number")]
    [InlineData("prop:ivl>-1", 5, "isn't a number")]
    [InlineData("prop:s>NaN", 5, "isn't a number")]
    [InlineData("prop:due=1.5", 5, "whole number of days")]
    [InlineData("prop:due=36501", 5, "whole number of days")]
    [InlineData("added:0", 6, "between 1 and 36500")]
    [InlineData("edited:x", 7, "between 1 and 36500")]
    [InlineData("rated:", 6, "between 1 and 36500")]
    [InlineData("rated:7:5", 6, "between 1 (Again) and 4 (Easy)")]
    [InlineData("rated:7:1:1", 6, "between 1 (Again) and 4 (Easy)")]
    public void An_invalid_query_says_where_and_why(string query, int position, string message)
    {
        var error = SearchQuery.Parse(query).Error;

        Assert.Equal(SearchQuery.InvalidCode, error.Code);
        Assert.Equal(position, error.Position);
        Assert.Contains(message, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_query_has_a_maximum_length()
    {
        Assert.True(SearchQuery.Parse(new string('(', 499) + "aa" + new string(')', 499)).IsSuccess);
        Assert.Equal(SearchQuery.TooLongError, SearchQuery.Parse(new string('a', 1001)).Error);
    }

    [Fact]
    public void A_query_has_a_maximum_number_of_terms()
    {
        Assert.True(SearchQuery.Parse(string.Join(' ', Enumerable.Repeat("a", 10))).IsSuccess);

        var error = SearchQuery.Parse(string.Join(' ', Enumerable.Repeat("a", 11))).Error;

        Assert.Equal((SearchQuery.InvalidCode, 20), (error.Code, error.Position));
        Assert.Contains("more than 10 terms", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_query_has_a_maximum_number_of_rated_filters()
    {
        Assert.True(SearchQuery.Parse(string.Join(' ', Enumerable.Repeat("rated:1", 5))).IsSuccess);

        var error = SearchQuery.Parse(string.Join(' ', Enumerable.Repeat("rated:1", 6))).Error;

        Assert.Equal((SearchQuery.InvalidCode, 40), (error.Code, error.Position));
        Assert.Contains("more than 5 'rated:' filters", error.Message, StringComparison.Ordinal);
    }

    private static SearchFilter Parse(string? query) => SearchQuery.Parse(query).Value;

    private static string Describe(SearchFilter filter, Func<string, string> describeText) => filter switch
    {
        SearchFilter.All all => $"({string.Join(" & ", all.Filters.Select(item => Describe(item, describeText)))})",
        SearchFilter.Any any => $"({string.Join(" | ", any.Filters.Select(item => Describe(item, describeText)))})",
        SearchFilter.Not not => $"!{Describe(not.Filter, describeText)}",
        SearchFilter.HasText text => describeText(text.Text),
        SearchFilter.InDeck deck => $"deck({deck.Path})",
        SearchFilter.HasTag tag => $"tag({tag.Tag})",
        SearchFilter.HasType type => $"type({type.Type})",
        SearchFilter.Is state => $"is({state.State})",
        SearchFilter.HasFlag flag => $"flag({flag.Flag.Value})",
        SearchFilter.HasProperty property => FormattableString.Invariant($"{property.Property} {property.Comparison} {property.Value}"),
        SearchFilter.DueIn due => $"due {due.Comparison} {due.Days}",
        SearchFilter.Added added => $"added({added.Days})",
        SearchFilter.Edited edited => $"edited({edited.Days})",
        SearchFilter.Rated rated => rated.Rating is null ? $"rated({rated.Days})" : $"rated({rated.Days} {rated.Rating})",
        _ => filter.ToString(),
    };
}
