using PromptCards.Learning.Domain.Services;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record HtmlFragment
{
    public static readonly Error InvalidError = new("html.invalid", "The HTML isn't well formed.");

    private HtmlFragment(string value) => Value = value;

    public string Value { get; }

    public static Result<HtmlFragment> Create(string value, IHtmlValidator validator) =>
        validator.IsValidFragment(value) ? new HtmlFragment(value) : InvalidError;

    public override string ToString() => Value;
}
