using System.Text.RegularExpressions;

namespace PromptCards.Learning.Application;

internal static partial class MediaReferences
{
    public const string Scheme = "media:";

    public static IEnumerable<Guid> FindIds(string html) =>
        Reference().Matches(html).Select(match => Guid.Parse(match.Groups[1].ValueSpan));

    [GeneratedRegex(Scheme + "([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Reference();
}
