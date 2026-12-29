using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed partial record ContentHash
{
    private ContentHash(string value) => Value = value;

    public string Value { get; }

    public static ContentHash Of(PromptContent content) => new(Convert.ToHexString(SHA256.HashData(
        Encoding.UTF8.GetBytes($"{Normalise(content.Question)}\u001F{Normalise(content.Answer)}"))));

    private static string Normalise(HtmlFragment html) =>
        CodeBlockOrWhitespace().Replace(html.Value, match => match.Value[0] == '<' ? match.Value : " ");

    [GeneratedRegex(@"<pre>.*?</pre>|\s+", RegexOptions.Singleline)]
    private static partial Regex CodeBlockOrWhitespace();
}
