using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

using PromptCards.Scheduling;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed partial class SearchQuery
{
    public const int MaxLength = 1000;

    public const int MaxTerms = 10;

    public const int MaxRatedTerms = 5;

    public const string InvalidCode = "search.invalid-query";

    public static readonly Error TooLongError = new("search.query-too-long", $"A search can't be longer than {MaxLength} characters.");

    private const string Or = "or";

    private static readonly Dictionary<string, SearchProperty> Properties = new()
    {
        ["ivl"] = SearchProperty.Interval,
        ["lapses"] = SearchProperty.Lapses,
        ["reps"] = SearchProperty.Reps,
        ["s"] = SearchProperty.Stability,
        ["d"] = SearchProperty.Difficulty,
        ["r"] = SearchProperty.Retrievability,
    };

    private static readonly Dictionary<string, SearchComparison> Comparisons = new()
    {
        ["="] = SearchComparison.Equal,
        ["!="] = SearchComparison.NotEqual,
        ["<"] = SearchComparison.Less,
        ["<="] = SearchComparison.AtMost,
        [">"] = SearchComparison.Greater,
        [">="] = SearchComparison.AtLeast,
    };

    private readonly string _text;
    private int _position;
    private int _terms;
    private int _ratedTerms;

    private SearchQuery(string text) => _text = text;

    private bool IsAtEnd => _position == _text.Length;

    private bool IsAtOr =>
        string.Compare(_text, _position, Or, 0, Or.Length, StringComparison.OrdinalIgnoreCase) == 0 && IsDelimiter(_position + Or.Length);

    public static Result<SearchFilter> Parse(string? text) =>
        string.IsNullOrWhiteSpace(text) ? new SearchFilter.All([])
        : text.Length > MaxLength ? TooLongError
        : new SearchQuery(text).ParseWhole();

    private static Error InvalidError(int position, string message) => new(InvalidCode, message, Position: position);

    private static Result<SearchFilter> ParseTerm(string prefix, string value, int start, int valueStart)
    {
        var filter = prefix.ToLowerInvariant() switch
        {
            "deck" => DeckPath.Create(value).OnSuccess(SearchFilter (path) => new SearchFilter.InDeck(path)),
            "tag" => Tag.Create(value).OnSuccess(SearchFilter (tag) => new SearchFilter.HasTag(tag)),
            "type" => ParseName<CardType>(value, type => new SearchFilter.HasType(type)),
            "is" => ParseName<SearchState>(value, state => new SearchFilter.Is(state)),
            "flag" => ParseFlag(value),
            "prop" => ParseProperty(value),
            "added" => ParseDays(value).OnSuccess(SearchFilter (days) => new SearchFilter.Added(days)),
            "edited" => ParseDays(value).OnSuccess(SearchFilter (days) => new SearchFilter.Edited(days)),
            "rated" => ParseRated(value),
            _ => InvalidError(start, $"'{prefix}:' isn't a filter. To search for this text, put it in quotes."),
        };

        return filter.IsFailure && filter.Error.Position is null ? InvalidError(valueStart, filter.Error.Message) : filter;
    }

    private static Result<SearchFilter> ParseName<T>(string value, Func<T, SearchFilter> filter)
        where T : struct, Enum
    {
        var names = Enum.GetNames<T>();

        return names.Contains(value, StringComparer.OrdinalIgnoreCase)
            ? filter(Enum.Parse<T>(value, ignoreCase: true))
            : ValueError($"Use one of: {string.Join(", ", names.Select(name => char.ToLowerInvariant(name[0]) + name[1..]))}.");
    }

    private static Result<SearchFilter> ParseFlag(string value) =>
        ParseWholeNumber(value, 0, int.MaxValue) is { } number
            ? PromptFlag.Create(number).OnSuccess(SearchFilter (flag) => new SearchFilter.HasFlag(flag))
            : PromptFlag.OutOfRangeError;

    private static Result<SearchFilter> ParseProperty(string value)
    {
        var match = PropertyPattern().Match(value);
        var name = match.Groups["name"].Value.ToLowerInvariant();
        if (!match.Success || (name != "due" && !Properties.ContainsKey(name)))
        {
            return ValueError($"Use one of {string.Join(", ", Properties.Keys.Prepend("due"))}, then =, !=, <, <=, > or >= and a number, such as prop:ivl>=10.");
        }

        var (comparison, number) = (Comparisons[match.Groups["comparison"].Value], match.Groups["number"].Value);
        if (name == "due")
        {
            return ParseWholeNumber(number, -MaximumInterval.MaxDays, MaximumInterval.MaxDays) is { } days
                ? new SearchFilter.DueIn(comparison, days)
                : ValueError($"A due date must be a whole number of days from today, at most {MaximumInterval.MaxDays} either way.");
        }

        return double.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) && double.IsFinite(amount)
            ? new SearchFilter.HasProperty(Properties[name], comparison, amount)
            : ValueError($"'{number}' isn't a number of 0 or more.");
    }

    private static Result<int> ParseDays(string value) =>
        ParseWholeNumber(value, 1, MaximumInterval.MaxDays) is { } days
            ? days
            : ValueError($"Use a whole number of days between 1 and {MaximumInterval.MaxDays}. 1 means today.");

    private static Result<SearchFilter> ParseRated(string value)
    {
        var parts = value.Split(':', 2);
        var rating = parts.Length == 2 ? (Rating?)ParseWholeNumber(parts[1], (int)Rating.Again, (int)Rating.Easy) : null;

        return parts.Length == 2 && rating is null
            ? ValueError("A rating must be between 1 (Again) and 4 (Easy).")
            : ParseDays(parts[0]).OnSuccess(SearchFilter (days) => new SearchFilter.Rated(days, rating));
    }

    private static int? ParseWholeNumber(string value, int min, int max) =>
        int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) && number >= min && number <= max
            ? number
            : null;

    private static Error ValueError(string message) => new(InvalidCode, message);

    [GeneratedRegex("^(?<name>[a-zA-Z]+)(?<comparison><=|>=|!=|=|<|>)(?<number>.+)$")]
    private static partial Regex PropertyPattern();

    private Result<SearchFilter> ParseWhole() => ParseAny(0).OnSuccess(Result<SearchFilter> (filter) =>
        IsAtEnd ? filter : InvalidError(_position, "This parenthesis has no opening one."));

    private Result<SearchFilter> ParseAny(int start)
    {
        var alternatives = new List<SearchFilter>();
        int? lastOr = null;
        while (true)
        {
            var all = ParseAll();
            if (all.IsFailure)
            {
                return all.Error;
            }

            var nextOr = !IsAtEnd && IsAtOr ? _position : (int?)null;
            if (all.Value.Count == 0)
            {
                return (lastOr ?? nextOr) is { } or
                    ? InvalidError(or, "'or' needs a search term on both sides. To search for the word, put it in quotes.")
                    : InvalidError(start, "There's nothing to search for here.");
            }

            alternatives.Add(all.Value is [var only] ? only : new SearchFilter.All(all.Value));
            if (nextOr is null)
            {
                return alternatives is [var single] ? single : new SearchFilter.Any(alternatives);
            }

            lastOr = nextOr;
            _position += Or.Length;
        }
    }

    private Result<List<SearchFilter>> ParseAll()
    {
        var filters = new List<SearchFilter>();
        SkipWhitespace();
        while (!IsAtEnd && _text[_position] != ')' && !IsAtOr)
        {
            var filter = ParseOne();
            if (filter.IsFailure)
            {
                return filter.Error;
            }

            filters.Add(filter.Value);
            SkipWhitespace();
        }

        return filters;
    }

    private Result<SearchFilter> ParseOne()
    {
        var start = _position;
        switch (_text[start])
        {
            case '-':
                _position++;

                return IsAtEnd || _text[_position] == ')' || char.IsWhiteSpace(_text[_position])
                    ? InvalidError(start, "'-' needs a search term right after it.")
                    : ParseOne().OnSuccess(filter => filter is SearchFilter.Not not ? not.Filter : new SearchFilter.Not(filter));
            case '(':
                _position++;

                return ParseAny(start).OnSuccess(filter => Close(filter, start));
            case var _ when ++_terms > MaxTerms:
                return InvalidError(start, $"A search can't have more than {MaxTerms} terms.");
            case '"':
                return ParseQuoted().OnSuccess(text => text.Length > 0
                    ? (Result<SearchFilter>)new SearchFilter.HasText(text)
                    : InvalidError(start, "There's nothing between the quotes."));
            default:
                return ParseWord();
        }
    }

    private Result<SearchFilter> Close(SearchFilter filter, int start)
    {
        if (IsAtEnd)
        {
            return InvalidError(start, "This parenthesis isn't closed.");
        }

        _position++;

        return filter;
    }

    private Result<SearchFilter> ParseWord()
    {
        var start = _position;
        while (!IsDelimiter(_position))
        {
            _position++;
        }

        var word = _text[start.._position];
        var colon = word.IndexOf(':', StringComparison.Ordinal);
        if (colon <= 0)
        {
            return new SearchFilter.HasText(word);
        }

        var (prefix, value, valueStart) = (word[..colon], word[(colon + 1)..], start + colon + 1);
        if (prefix.Equals("rated", StringComparison.OrdinalIgnoreCase) && ++_ratedTerms > MaxRatedTerms)
        {
            return InvalidError(start, $"A search can't have more than {MaxRatedTerms} 'rated:' filters.");
        }

        return value.Length == 0 && !IsAtEnd && _text[_position] == '"'
            ? ParseQuoted().OnSuccess(quoted => ParseTerm(prefix, quoted, start, valueStart))
            : ParseTerm(prefix, value, start, valueStart);
    }

    private Result<string> ParseQuoted()
    {
        var start = _position++;
        var text = new StringBuilder();
        while (!IsAtEnd && _text[_position] != '"')
        {
            if (_text[_position] == '\\' && _position + 1 < _text.Length && _text[_position + 1] is '"' or '\\')
            {
                _position++;
            }

            text.Append(_text[_position++]);
        }

        if (IsAtEnd)
        {
            return InvalidError(start, "This quote isn't closed.");
        }

        _position++;

        return text.ToString();
    }

    private void SkipWhitespace()
    {
        while (!IsAtEnd && char.IsWhiteSpace(_text[_position]))
        {
            _position++;
        }
    }

    private bool IsDelimiter(int position) =>
        position >= _text.Length || _text[position] is '(' or ')' or '"' || char.IsWhiteSpace(_text[position]);
}
