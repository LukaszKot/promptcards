using PromptCards.Learning.Domain.ValueObjects;

namespace PromptCards.Learning.UnitTests;

public class HtmlFragmentTests
{
    [Theory]
    [InlineData("")]
    [InlineData("Plain text")]
    [InlineData("<h1>H</h1>\n<p>List&lt;int&gt; &amp; <del>s</del> <em>e</em><br>\ny</p>\n<hr>")]
    [InlineData("<p><span class=\"math\">\\(x^2\\)</span></p>\n<div class=\"math\">\n\\[\ny\n\\]</div>")]
    [InlineData("<ul>\n<li><input disabled=\"disabled\" type=\"checkbox\" checked=\"checked\"> a</li>\n</ul>")]
    [InlineData("<table>\n<thead>\n<tr>\n<th>a</th>\n</tr>\n</thead>\n<tbody>\n<tr>\n<td>1</td>\n</tr>\n</tbody>\n</table>")]
    [InlineData("<pre><code class=\"language-cs\">if (a&lt;b) {}\n</code></pre>")]
    [InlineData("<p><img src=\"media:0197\" alt=\"cat\" /></p>")]
    public void Valid_HTML_is_kept_as_it_is(string value) => Assert.Equal(value, HtmlFragment.Create(value).Value.Value);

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
    public void Malformed_HTML_is_refused(string value) => Assert.Equal(HtmlFragment.Invalid, HtmlFragment.Create(value).Error);

    [Theory]
    [InlineData("<!DOCTYPE html>")]
    [InlineData("<html><body>x</body></html>")]
    [InlineData("<body class=\"a\">x")]
    [InlineData("</body>")]
    [InlineData("</body></html>x")]
    public void A_whole_document_is_not_a_fragment(string value) => Assert.Equal(HtmlFragment.Invalid, HtmlFragment.Create(value).Error);
}
