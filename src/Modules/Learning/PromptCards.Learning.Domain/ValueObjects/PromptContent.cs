namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record PromptContent(HtmlFragment Question, HtmlFragment Answer)
{
    private PromptContent()
        : this(null!, null!)
    {
    }

    public ContentHash Hash() => ContentHash.Of(this);
}
