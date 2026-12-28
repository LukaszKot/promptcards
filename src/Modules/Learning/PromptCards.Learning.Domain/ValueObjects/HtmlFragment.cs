using AngleSharp.Html.Parser;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record HtmlFragment
{
    public static readonly Error Invalid = new("html.invalid", "The HTML isn't well formed.");

    private HtmlFragment(string value) => Value = value;

    public string Value { get; }

    public static Result<HtmlFragment> Create(string value) => ParsesWithoutErrors(value) ? new HtmlFragment(value) : Invalid;

    public override string ToString() => Value;

    private static bool ParsesWithoutErrors(string value)
    {
        var valid = true;
        var parser = new HtmlParser();
        parser.Error += (_, _) => valid = false;
        using var document = parser.ParseDocument($"<!DOCTYPE html><html><head><title>Prompt</title></head><body>{value}</body></html>");

        return valid;
    }
}
