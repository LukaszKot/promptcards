using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed partial class ClozeText
{
    public const string StartMarker = "\u2E28\uE000\u2E28";
    public const string EndMarker = "\u2E29\uE000\u2E29";

    public static readonly Error NoDeletionError = new("cloze.no-deletion", "A Cloze card needs at least one deletion, such as {{c1::answer}}.");
    public static readonly Error UnclosedError = new("cloze.unclosed", "A cloze deletion isn't closed. Braces inside a deletion must be in pairs, and it must end with }}.");
    public static readonly Error EmptyError = new("cloze.empty", "A cloze deletion has no text.");
    public static readonly Error NumberOutOfRangeError = new("cloze.number-out-of-range", "A cloze number must be between 1 and 50.");

    private readonly IReadOnlyList<Part> _parts;

    private ClozeText(IReadOnlyList<Part> parts)
    {
        _parts = parts;
        Ordinals = parts.OfType<Deletion>()
            .SelectMany(deletion => deletion.Ordinals)
            .Distinct()
            .OrderBy(ordinal => ordinal.Value)
            .ToList();
    }

    public IReadOnlyList<PromptOrdinal> Ordinals { get; }

    public static Result<ClozeText> Parse(string text)
    {
        var parts = new List<Part>();
        var open = new Stack<Deletion>();
        var literal = new StringBuilder();
        var position = 0;

        while (position < text.Length)
        {
            var current = open.TryPeek(out var deletion) ? deletion : null;
            var opening = current is { Hint: not null } ? Match.Empty : Opening().Match(text, position);

            if (opening.Success)
            {
                var numbers = opening.Groups[1].Value.Split(',').Select(ParseNumber).ToList();
                if (Result.Combine([.. numbers]) is { IsFailure: true } invalid)
                {
                    return invalid.Error;
                }

                AddLiteral();
                position += opening.Length;
                var opened = new Deletion([.. numbers.Select(number => number.Value)], position);
                open.Push(opened);
                parts.Add(opened);
            }
            else if (current is { OpenBraces: 0 } && StartsWith("}}"))
            {
                if (string.IsNullOrWhiteSpace(text[current.Start..(current.AnswerEnd ?? position)]))
                {
                    return EmptyError;
                }

                AddLiteral();
                current.IsMultiline = text.AsSpan(current.Start, (current.AnswerEnd ?? position) - current.Start).ContainsAny('\r', '\n');
                parts.Add(new End(open.Pop()));
                position += 2;
            }
            else if (current is { OpenBraces: 0, Hint: null } && StartsWith("::"))
            {
                AddLiteral();
                current.AnswerEnd = position;
                current.Hint = new StringBuilder();
                position += 2;
            }
            else
            {
                current?.Count(text[position]);
                (current?.Hint ?? literal).Append(text[position]);
                position++;
            }
        }

        AddLiteral();

        return open.Count > 0 ? UnclosedError
            : parts.OfType<Deletion>().Any() ? new ClozeText(parts)
            : NoDeletionError;

        bool StartsWith(string value) => text.AsSpan(position).StartsWith(value, StringComparison.Ordinal);

        void AddLiteral()
        {
            if (literal.Length > 0)
            {
                parts.Add(new Literal(literal.ToString()));
                literal.Clear();
            }
        }
    }

    public string ToQuestion(PromptOrdinal ordinal)
    {
        var markdown = new StringBuilder();
        Deletion? hidden = null;

        foreach (var part in _parts)
        {
            switch (part)
            {
                case Deletion deletion when hidden is null && deletion.Ordinals.Contains(ordinal):
                    hidden = deletion;
                    markdown.Append($"{StartMarker}[{StartMarker}{EndMarker}{deletion.Placeholder}]{EndMarker}");
                    break;
                case End end when end.Deletion == hidden:
                    hidden = null;
                    break;
                case Literal literal when hidden is null:
                    markdown.Append(literal.Text);
                    break;
            }
        }

        return markdown.ToString();
    }

    public string ToAnswer(PromptOrdinal ordinal)
    {
        var markdown = new StringBuilder();

        foreach (var part in _parts)
        {
            markdown.Append(part switch
            {
                Literal literal => literal.Text,
                Deletion deletion when deletion.IsMarkedFor(ordinal) => StartMarker,
                End end when end.Deletion.IsMarkedFor(ordinal) => EndMarker,
                _ => "",
            });
        }

        return markdown.ToString();
    }

    private static Result<PromptOrdinal> ParseNumber(string number) =>
        int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && PromptOrdinal.Create(value) is { IsSuccess: true } ordinal
            ? ordinal
            : NumberOutOfRangeError;

    [GeneratedRegex(@"\G\{\{c([0-9]+(?:,[0-9]+)*)::")]
    private static partial Regex Opening();

    private abstract class Part;

    private sealed class Literal(string text) : Part
    {
        public string Text { get; } = text;
    }

    private sealed class End(Deletion deletion) : Part
    {
        public Deletion Deletion { get; } = deletion;
    }

    private sealed class Deletion(IReadOnlyList<PromptOrdinal> ordinals, int start) : Part
    {
        public IReadOnlyList<PromptOrdinal> Ordinals { get; } = ordinals;

        public int Start { get; } = start;

        public int? AnswerEnd { get; set; }

        public StringBuilder? Hint { get; set; }

        public int OpenBraces { get; private set; }

        public bool IsMultiline { get; set; }

        public string Placeholder => Hint?.ToString() is { } hint && !string.IsNullOrWhiteSpace(hint) ? hint : "...";

        public bool IsMarkedFor(PromptOrdinal ordinal) => !IsMultiline && Ordinals.Contains(ordinal);

        public void Count(char character) => OpenBraces = character switch
        {
            '{' => OpenBraces + 1,
            '}' when OpenBraces > 0 => OpenBraces - 1,
            _ => OpenBraces,
        };
    }
}
