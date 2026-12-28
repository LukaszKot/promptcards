using PromptCards.Learning.Infrastructure.Html;

namespace PromptCards.Learning.UnitTests;

public class AngleSharpHtmlValidatorTests
{
    private readonly AngleSharpHtmlValidator _validator = new();

    [Theory]
    [InlineData("")]
    [InlineData("Plain text")]
    [InlineData("<h1>H</h1>\n<p>List&lt;int&gt; &amp; <del>s</del> <em>e</em><br>\ny</p>\n<hr>")]
    [InlineData("<p><span class=\"math\">\\(x^2\\)</span></p>\n<div class=\"math\">\n\\[\ny\n\\]</div>")]
    [InlineData("<ul>\n<li><input disabled=\"disabled\" type=\"checkbox\" checked=\"checked\"> a</li>\n</ul>")]
    [InlineData("<table>\n<thead>\n<tr>\n<th>a</th>\n</tr>\n</thead>\n<tbody>\n<tr>\n<td>1</td>\n</tr>\n</tbody>\n</table>")]
    [InlineData("<pre><code class=\"language-cs\">if (a&lt;b) {}\n</code></pre>")]
    [InlineData("<p><img src=\"media:0197\" alt=\"cat\" /></p>")]
    public void Well_formed_HTML_is_valid(string value) => Assert.True(_validator.IsValidFragment(value));

    [Theory]
    [InlineData("<b>x")]
    [InlineData("</b>")]
    [InlineData("<b><i>x</b></i>")]
    [InlineData("<p")]
    [InlineData("a < b")]
    [InlineData("List<int>")]
    [InlineData("a &amp b")]
    [InlineData("<p id=\"a\" id=\"b\">x</p>")]
    [InlineData("<p><div>x</div></p>")]
    [InlineData("<table><p>x</p></table>")]
    [InlineData("<!-- x")]
    [InlineData("<script>x")]
    [InlineData("<textarea>x")]
    [InlineData("<plaintext>x")]
    public void Malformed_HTML_is_not_valid(string value) => Assert.False(_validator.IsValidFragment(value));

    [Theory]
    [InlineData("<!DOCTYPE html>")]
    [InlineData("<html><body>x</body></html>")]
    [InlineData("<body class=\"a\">x")]
    [InlineData("</body>")]
    [InlineData("</body></html>x")]
    public void A_whole_document_is_not_a_valid_fragment(string value) => Assert.False(_validator.IsValidFragment(value));
}
