using AngleSharp.Html.Parser;

using PromptCards.Learning.Domain.Services;

namespace PromptCards.Learning.Infrastructure.Html;

public sealed class AngleSharpHtmlValidator : IHtmlValidator
{
    public bool IsValidFragment(string html)
    {
        var valid = true;
        var parser = new HtmlParser();
        parser.Error += (_, _) => valid = false;
        using var document = parser.ParseDocument($"<!DOCTYPE html><html><head><title>Prompt</title></head><body>{html}</body></html>");

        return valid;
    }
}
