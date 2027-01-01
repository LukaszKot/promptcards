using System.Text;
using System.Text.RegularExpressions;

using AngleSharp;
using AngleSharp.Dom;
using AngleSharp.Html;

using Ganss.Xss;

using Markdig;
using Markdig.Extensions.EmphasisExtras;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

using PromptCards.Learning.Domain.Services;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Infrastructure.Html;

public sealed partial class MarkdigRenderer : IMarkdownRenderer
{
    public static readonly Error TooDeeplyNestedError = new("markdown.too-deeply-nested", "The Markdown is nested too deeply.");

    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .DisableHtml()
        .UsePipeTables()
        .UseTaskLists()
        .UseEmphasisExtras(EmphasisExtraOptions.Strikethrough)
        .UseMathematics()
        .Build();

    private static readonly HtmlSanitizer Sanitizer = CreateSanitizer();

    public Result<string> Render(string markdown)
    {
        string html;
        try
        {
            var document = Markdown.Parse(RemoveForbiddenCharacters(markdown), Pipeline);
            RemoveMarkersFromUrls(document);
            html = document.ToHtml(Pipeline);
        }
        catch (ArgumentException)
        {
            return TooDeeplyNestedError;
        }

        using var sanitized = Sanitizer.SanitizeDom(html);
        var body = sanitized.Body!;
        RemoveImagesWithoutSource(body);
        MarkClozes(body);

        return body.ChildNodes.ToHtml(HtmlMarkupFormatter.Instance);
    }

    private static HtmlSanitizer CreateSanitizer()
    {
        var sanitizer = new HtmlSanitizer(new HtmlSanitizerOptions
        {
            AllowedTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "h1", "h2", "h3", "h4", "h5", "h6", "p", "br", "hr", "blockquote", "div", "span",
                "em", "strong", "del", "code", "pre", "a", "img",
                "ul", "ol", "li", "input", "table", "thead", "tbody", "tr", "th", "td",
            },
            AllowedAttributes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "href", "src", "alt", "title", "class", "style", "start", "type", "checked", "disabled",
            },
            AllowedCssProperties = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "text-align" },
            AllowedClasses = new HashSet<string>(StringComparer.Ordinal) { "math", "contains-task-list", "task-list-item" },
            AllowedSchemes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "http", "https", "mailto", "media" },
            UriAttributes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "href", "src" },
        });
        sanitizer.RemovingCssClass += (_, e) => e.Cancel = LanguageClass().IsMatch(e.CssClass);
        sanitizer.FilterUrl += (_, e) => e.SanitizedUrl = IsAllowedUrl(e.Tag, e.OriginalUrl) ? e.SanitizedUrl : null;

        return sanitizer;
    }

    private static bool IsAllowedUrl(IElement element, string url) =>
        element.LocalName == "img" ? MediaUrl().IsMatch(url) : WebOrMailUrl().IsMatch(url);

    private static string RemoveForbiddenCharacters(string markdown)
    {
        var allowed = new StringBuilder(markdown.Length);
        foreach (var rune in markdown.EnumerateRunes())
        {
            if (!IsForbidden(rune))
            {
                allowed.Append(rune);
            }
        }

        return allowed.ToString();
    }

    private static bool IsForbidden(Rune rune) =>
        (Rune.IsControl(rune) && rune.Value is not ('\t' or '\n' or '\r'))
        || rune.Value is >= 0xFDD0 and <= 0xFDEF
        || (rune.Value & 0xFFFE) == 0xFFFE;

    private static void RemoveMarkersFromUrls(MarkdownDocument document)
    {
        foreach (var link in document.Descendants<LinkInline>())
        {
            link.Url = RemoveMarkers(link.GetDynamicUrl?.Invoke() ?? link.Url ?? "");
            link.GetDynamicUrl = null;
        }
    }

    private static void RemoveImagesWithoutSource(IElement body)
    {
        foreach (var image in body.QuerySelectorAll("img:not([src])"))
        {
            image.Remove();
        }
    }

    private static void MarkClozes(IElement body)
    {
        foreach (var attribute in body.QuerySelectorAll("*").SelectMany(element => element.Attributes))
        {
            attribute.Value = RemoveMarkers(attribute.Value);
        }

        var starts = new Stack<IText>();
        foreach (var marker in body.Descendants<IText>().ToList().SelectMany(IsolateMarkers).ToList())
        {
            if (marker.Data == ClozeText.StartMarker)
            {
                starts.Push(marker);
            }
            else if (starts.TryPop(out var start))
            {
                Wrap(start, marker);
                start.Remove();
                marker.Remove();
            }
            else
            {
                marker.Remove();
            }
        }

        foreach (var unmatched in starts)
        {
            unmatched.Remove();
        }
    }

    private static IEnumerable<IText> IsolateMarkers(IText text)
    {
        while (Marker().Match(text.Data) is { Success: true } match)
        {
            var marker = match.Index > 0 ? text.Split(match.Index) : text;
            text = marker.Split(match.Length);
            yield return marker;
        }
    }

    private static void Wrap(IText start, IText end)
    {
        if (start.NextSibling == end || start.ParentElement != end.ParentElement || start.ParentElement!.Closest("code, .math") is not null)
        {
            return;
        }

        var span = start.Owner!.CreateElement("span");
        span.ClassName = "cloze";
        while (start.NextSibling is { } sibling && sibling != end)
        {
            span.AppendChild(sibling);
        }

        start.ParentElement.InsertBefore(span, end);
    }

    private static string RemoveMarkers(string value) => Marker().Replace(value, "");

    [GeneratedRegex(ClozeText.StartMarker + "|" + ClozeText.EndMarker)]
    private static partial Regex Marker();

    [GeneratedRegex(@"\Alanguage-[\w+#.-]+\z")]
    private static partial Regex LanguageClass();

    [GeneratedRegex(@"\Amedia:[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}\z", RegexOptions.IgnoreCase)]
    private static partial Regex MediaUrl();

    [GeneratedRegex(@"\A(https?://|mailto:)", RegexOptions.IgnoreCase)]
    private static partial Regex WebOrMailUrl();
}
