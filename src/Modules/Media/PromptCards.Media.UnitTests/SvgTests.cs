using System.Diagnostics;
using System.Text;

using PromptCards.Media.Domain.ValueObjects;

namespace PromptCards.Media.UnitTests;

public class SvgTests
{
    private const string Open = "<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" viewBox=\"0 0 10 10\">";
    private const string Close = "</svg>";

    [Theory]
    [InlineData("<defs><linearGradient id=\"g\" gradientUnits=\"userSpaceOnUse\"><stop offset=\"0\" stop-color=\"red\" /></linearGradient></defs><rect fill=\"url(#g)\" width=\"5\" height=\"5\" />")]
    [InlineData("<g style=\"fill: url('#g'); stroke: #000\"><path d=\"M0 0L1 1\" /></g>")]
    [InlineData("<style>.a { fill: url( #g ); font-family: sans-serif }</style><text class=\"a\" x=\"1\" y=\"2\">a <tspan>b</tspan> c</text>")]
    [InlineData("<symbol id=\"s\"><circle r=\"1\" /></symbol><use href=\"#s\" /><use xlink:href=\"#s\" />")]
    [InlineData("<image href=\"data:image/png;base64,iVBORw0KGgo=\" width=\"1\" height=\"1\" />")]
    [InlineData("<title>A &amp; B</title><desc>x &lt; y</desc>")]
    public void Drawing_content_is_kept(string content) => Assert.Equal(Open + content + Close, Sanitize(Open + content + Close));

    [Theory]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("<script xmlns=\"http://www.w3.org/1999/xhtml\">alert(1)</script>")]
    [InlineData("<foreignObject><div xmlns=\"http://www.w3.org/1999/xhtml\" onclick=\"alert(1)\">x</div></foreignObject>")]
    [InlineData("<set attributeName=\"href\" to=\"javascript:alert(1)\" />")]
    [InlineData("<animate attributeName=\"href\" values=\"javascript:alert(1)\" />")]
    [InlineData("<unknown><script>alert(1)</script></unknown>")]
    [InlineData("<!-- comment --><?xml-stylesheet href=\"https://example.com/a.css\"?>")]
    [InlineData("<style>@import 'https://example.com/a.css';</style>")]
    [InlineData("<style>@im<unknown>x</unknown>port 'https://example.com/a.css';</style>")]
    [InlineData("<style>@IMPORT 'https://example.com/a.css';</style>")]
    [InlineData("<style>.a { fill: url(https://example.com/a.svg#b) }</style>")]
    [InlineData("<style>.a { fill: url(  \"https://example.com/a.svg\") }</style>")]
    [InlineData("<style>.a { fill: \\75 rl(https://example.com/a.svg) }</style>")]
    [InlineData("<style>.a { mask-image: image-set('https://example.com/a.png' 1x) }</style>")]
    [InlineData("<style>.a { mask-image: image('https://example.com/a.png') }</style>")]
    [InlineData("<style>.a { fill: url(\u00a0#b) }</style>")]
    [InlineData("<style>.a { fill: url(#b); mask: url(//example.com/a.svg) }</style>")]
    public void Anything_that_runs_or_loads_is_removed(string content) => Assert.Equal(Open + Close, Sanitize(Open + content + Close).Replace(" />", ">" + Close));

    [Theory]
    [InlineData("onclick=\"alert(1)\"")]
    [InlineData("onload=\"alert(1)\"")]
    [InlineData("href=\"https://example.com/a.svg#b\"")]
    [InlineData("href=\" https://example.com/a.svg\"")]
    [InlineData("href=\"javascript:alert(1)\"")]
    [InlineData("href=\"data:image/svg+xml;base64,PHN2Zy8+\"")]
    [InlineData("href=\"data:text/html,x\"")]
    [InlineData("xlink:href=\"https://example.com/a.png\"")]
    [InlineData("style=\"fill: url(https://example.com/a.svg#b)\"")]
    [InlineData("fill=\"url(https://example.com/a.svg#b)\"")]
    [InlineData("mask=\"u\\72l(https://example.com/a.svg#b)\"")]
    public void An_attribute_that_runs_or_loads_is_removed(string attribute)
    {
        foreach (var element in new[] { "image", "use", "a" })
        {
            Assert.Equal(
                $"{Open}<{element} id=\"i\" />{Close}",
                Sanitize($"{Open}<{element} id=\"i\" {attribute} />{Close}"));
        }
    }

    [Fact]
    public void Only_an_image_may_embed_a_data_URL() =>
        Assert.Equal($"{Open}<use />{Close}", Sanitize($"{Open}<use href=\"data:image/png;base64,iVBORw0KGgo=\" />{Close}"));

    [Fact]
    public void A_link_loses_its_target_and_keeps_its_content() =>
        Assert.Equal(
            $"{Open}<a><text>x</text></a>{Close}",
            Sanitize($"{Open}<a href=\"https://example.com\"><text>x</text></a>{Close}"));

    [Fact]
    public void Editor_metadata_is_removed()
    {
        var svg = Open.Replace(" viewBox", " xmlns:e=\"urn:editor\" viewBox", StringComparison.Ordinal);

        Assert.Equal($"{Open}<g />{Close}", Sanitize($"{svg}<e:view zoom=\"1\" /><g e:label=\"layer\" />{Close}"));
    }

    [Fact]
    public void A_declaration_and_DOCTYPE_are_dropped() =>
        Assert.Equal(
            $"{Open}<g />{Close}",
            Sanitize(
                "<?xml version=\"1.0\" standalone=\"no\"?><!DOCTYPE svg PUBLIC \"-//W3C//DTD SVG 1.1//EN\" \"http://www.w3.org/Graphics/SVG/1.1/DTD/svg11.dtd\">"
                + $"{Open}<g />{Close}"));

    [Fact]
    public void Sanitising_again_changes_nothing()
    {
        var once = Sanitize($"{Open}\r\n  <text style=\"a:b;\n c:d\">a&#xD;b\u00e9</text>\n<script/>{Close}");

        Assert.Equal(once, Sanitize(once));
    }

    [Fact]
    public void Another_encoding_becomes_UTF_8()
    {
        var bytes = Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes($"{Open}<text>\u00e9</text>{Close}")).ToArray();

        Assert.Equal($"{Open}<text>\u00e9</text>{Close}", Encoding.UTF8.GetString(ImageContent.Create(bytes).Value.Bytes.Span));
    }

    [Theory]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"><g></svg>")]
    [InlineData("<svg><g /></svg>")]
    [InlineData("<!DOCTYPE svg [<!ENTITY a \"aaaa\"><!ENTITY b \"&a;&a;\">]><svg xmlns=\"http://www.w3.org/2000/svg\"><text>&b;</text></svg>")]
    [InlineData("<!DOCTYPE svg [<!ENTITY a SYSTEM \"file:///etc/passwd\">]><svg xmlns=\"http://www.w3.org/2000/svg\"><text>&a;</text></svg>")]
    public void A_broken_SVG_is_refused(string svg) =>
        Assert.Equal(ImageContent.InvalidSvgError, ImageContent.Create(Encoding.UTF8.GetBytes(svg)).Error);

    [Fact]
    public void A_deeply_nested_SVG_is_refused()
    {
        Assert.True(ImageContent.Create(Encoding.UTF8.GetBytes(Nested(256))).IsSuccess);
        Assert.Equal(ImageContent.InvalidSvgError, ImageContent.Create(Encoding.UTF8.GetBytes(Nested(257))).Error);

        static string Nested(int depth) => Open + Repeat("<g>", depth) + Repeat("</g>", depth) + Close;
    }

    [Theory]
    [InlineData("<g/><b/>", 90_000)]
    [InlineData("<!--a-->", 90_000)]
    [InlineData("<g/>", 1_000_000)]
    public void Many_nodes_are_sanitised_quickly(string node, int count) => AssertQuick(Open + Repeat(node, count) + Close);

    [Fact]
    public void Many_attributes_are_sanitised_quickly() =>
        AssertQuick($"{Open}<g {string.Concat(Enumerable.Range(0, 100_000).Select(i => $"a{i}=\"\" "))}/>{Close}");

    [Fact]
    public void Many_namespaces_are_sanitised_quickly() =>
        AssertQuick($"{Open}<g {string.Concat(Enumerable.Range(0, 50_000).Select(i => $"xmlns:a{i}=\"b{i}\" "))}>{Repeat("<g/>", 50_000)}</g>{Close}");

    private static string Repeat(string text, int count) => string.Concat(Enumerable.Repeat(text, count));

    private static void AssertQuick(string svg)
    {
        var bytes = Encoding.UTF8.GetBytes(svg);
        var watch = Stopwatch.StartNew();

        Assert.True(ImageContent.Create(bytes).IsSuccess);
        Assert.InRange(watch.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(4));
    }

    private static string Sanitize(string svg)
    {
        var image = ImageContent.Create(Encoding.UTF8.GetBytes(svg)).Value;
        Assert.Equal("image/svg+xml", image.Mime.Value);
        Assert.Equal(image.Bytes.Length, image.Size.Bytes);

        return Encoding.UTF8.GetString(image.Bytes.Span);
    }
}
