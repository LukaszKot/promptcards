using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.Learning.Infrastructure.Html;

namespace PromptCards.Learning.UnitTests;

public class MarkdigRendererTests
{
    private const string Media = "media:0197d1c2-0000-7000-8000-000000000001";

    private readonly MarkdigRenderer _renderer = new();
    private readonly AngleSharpHtmlValidator _validator = new();

    public static TheoryData<string> GoldenCases => new(Directory
        .GetFiles(GoldenFile.PathOf("Markdown"), "*.md")
        .Select(path => Path.GetFileNameWithoutExtension(path)!)
        .Order());

    [Theory]
    [MemberData(nameof(GoldenCases))]
    public void Markdown_renders_as_in_its_golden_file(string name)
    {
        var html = Render(File.ReadAllText(GoldenFile.PathOf($"Markdown/{name}.md")));

        GoldenFile.AssertMatches($"Markdown/{name}.html", html);
        Assert.True(_validator.IsValidFragment(html));
    }

    [Theory]
    [InlineData("List<int>", "<p>List&lt;int&gt;</p>\n")]
    [InlineData("<script>alert(1)</script>", "<p>&lt;script&gt;alert(1)&lt;/script&gt;</p>\n")]
    [InlineData("<img src=x onerror=alert(1)>", "<p>&lt;img src=x onerror=alert(1)&gt;</p>\n")]
    public void Raw_HTML_is_shown_as_text(string markdown, string html) => Assert.Equal(html, Render(markdown));

    [Theory]
    [InlineData("[x](javascript:alert(1))")]
    [InlineData("[x](JavaScript:alert(1))")]
    [InlineData("[x](java&#10;script:alert(1))")]
    [InlineData("[x](data:text/html,x)")]
    [InlineData("[x](" + Media + ")")]
    [InlineData("[x](/relative)")]
    [InlineData("[x](//example.com)")]
    [InlineData("[x](#fragment)")]
    [InlineData("[x][r]\n\n[r]: javascript:alert(1)")]
    public void Any_other_link_loses_its_target(string markdown) => Assert.Equal("<p><a>x</a></p>\n", Render(markdown));

    [Theory]
    [InlineData("http://example.com/")]
    [InlineData("https://example.com/")]
    [InlineData("mailto:a@example.com")]
    public void Web_and_mail_links_keep_their_target(string url) =>
        Assert.Equal($"<p><a href=\"{url}\">x</a></p>\n", Render($"[x]({url})"));

    [Theory]
    [InlineData("https://example.com/cat.png")]
    [InlineData("data:image/png;base64,AAAA")]
    [InlineData("cat.png")]
    [InlineData("//example.com/cat.png")]
    [InlineData("media:cat")]
    [InlineData("media:")]
    [InlineData(Media + "/../x")]
    [InlineData("javascript:alert(1)")]
    public void An_image_from_any_other_URL_is_removed(string url) =>
        Assert.Equal("<p>a  b</p>\n", Render($"a ![cat]({url}) b"));

    [Fact]
    public void A_media_image_is_kept() =>
        Assert.Equal($"<p><img src=\"{Media}\" alt=\"cat\"></p>\n", Render($"![cat]({Media})"));

    [Theory]
    [InlineData("cs", " class=\"language-cs\"")]
    [InlineData("c++", " class=\"language-c++\"")]
    [InlineData("objective-c", " class=\"language-objective-c\"")]
    [InlineData("x\"onclick=\"y", "")]
    [InlineData("<b>", "")]
    public void Only_a_plain_language_name_becomes_a_class(string language, string attribute) =>
        Assert.Equal($"<pre><code{attribute}>x\n</code></pre>\n", Render($"```{language}\nx\n```"));

    [Theory]
    [InlineData("{{c1::_x_}} y", "<p><span class=\"cloze\"><em>x</em></span> y</p>\n")]
    [InlineData("_y_{{c1::x}}", "<p><em>y</em><span class=\"cloze\">x</span></p>\n")]
    [InlineData("**y {{c1::x}}**", "<p><strong>y <span class=\"cloze\">x</span></strong></p>\n")]
    [InlineData("{{c1::x}}(y)", "<p><span class=\"cloze\">x</span>(y)</p>\n")]
    [InlineData("[{{c1::x}}](http://example.com/{{c1::y}})", "<p><a href=\"http://example.com/y\"><span class=\"cloze\">x</span></a></p>\n")]
    [InlineData("[y][r]\n\n[r]: http://example.com/{{c1::x}}", "<p><a href=\"http://example.com/x\">y</a></p>\n")]
    [InlineData("![{{c1::x}}](media:{{c1::0197d1c2-0000-7000-8000-000000000001}})", "<p><img src=\"" + Media + "\" alt=\"x\"></p>\n")]
    [InlineData("{{c1::a {{c1::b}} c}}", "<p><span class=\"cloze\">a <span class=\"cloze\">b</span> c</span></p>\n")]
    [InlineData("{{c1::$x$}}", "<p><span class=\"cloze\"><span class=\"math\">\\(x\\)</span></span></p>\n")]
    [InlineData("$y={{c1::x}}$", "<p><span class=\"math\">\\(y=x\\)</span></p>\n")]
    [InlineData("`{{c1::x}}`", "<p><code>x</code></p>\n")]
    [InlineData("{{c1::`x`}}", "<p><span class=\"cloze\"><code>x</code></span></p>\n")]
    [InlineData("*a {{c1::b* c}}", "<p><em>a b</em> c</p>\n")]
    [InlineData("{{c1::```cs\nx\n```}}", "<pre><code class=\"language-cs\">x\n</code></pre>\n")]
    public void Revealed_text_is_marked_where_a_span_is_safe(string text, string html) =>
        Assert.Equal(html, Render(ClozeText.Parse(text).Value.ToAnswer(PromptOrdinal.Create(1).Value)));

    [Theory]
    [InlineData("{{c1::x}}(y)", "<p><span class=\"cloze\">[...]</span>(y)</p>\n")]
    [InlineData("- {{c1::y::x}} z", "<ul>\n<li><span class=\"cloze\">[x]</span> z</li>\n</ul>\n")]
    [InlineData("{{c1::y::x}}\n\n[x]: http://example.com", "<p><span class=\"cloze\">[x]</span></p>\n")]
    [InlineData("$y={{c1::x}}$", "<p><span class=\"math\">\\(y=[...]\\)</span></p>\n")]
    [InlineData("```\n{{c1::x}}\n```", "<pre><code>[...]\n</code></pre>\n")]
    public void Hidden_text_is_a_placeholder(string text, string html) =>
        Assert.Equal(html, Render(ClozeText.Parse(text).Value.ToQuestion(PromptOrdinal.Create(1).Value)));

    [Theory]
    [InlineData("")]
    [InlineData(" \n")]
    public void Blank_Markdown_renders_as_nothing(string markdown) => Assert.Equal("", Render(markdown));

    [Fact]
    public void Characters_that_HTML_does_not_allow_are_removed() =>
        Assert.Equal("<p>abcdef 😀</p>\n", Render("a\0b\u0001c\u007Fd\uFFFEe\uFDD0f 😀"));

    [Fact]
    public void Markdown_nested_too_deeply_is_refused() =>
        Assert.Equal(MarkdigRenderer.TooDeeplyNestedError, _renderer.Render(new string('>', 5000) + "x").Error);

    [Fact]
    public void Random_Markdown_renders_as_valid_HTML()
    {
        string[] pieces =
        [
            "a", " ", "\n", "\n\n", "    ", "*", "**", "_", "~~", "`", "```", "$", "$$", "[", "]", "(", ")", "![", "](media:x)", "](http://a.b)",
            "<", ">", "<b>", "</p>", "&", "&amp;", "&#0;", "&#1;", "&#x80;", "&#xFFFE;", "|", "|-|", "- ", "- [ ] ", "1. ", "# ", "> ", "---", "\\", "\"", "\u0001",
            ClozeText.StartMarker, ClozeText.EndMarker, "\t", "\r", ":", "=", "😀",
        ];
        var random = new Random(229);

        for (var i = 0; i < 3000; i++)
        {
            var markdown = string.Concat(Enumerable.Range(0, random.Next(1, 30)).Select(_ => pieces[random.Next(pieces.Length)]));
            var html = Render(markdown);

            Assert.True(_validator.IsValidFragment(html), $"{markdown}\n=>\n{html}");
            Assert.DoesNotContain('\uE000', html);
        }
    }

    private string Render(string markdown) => _renderer.Render(markdown).Value;
}
