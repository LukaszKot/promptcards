using PromptCards.Learning.Domain.Services;

namespace PromptCards.Learning.UnitTests;

internal sealed class StubHtmlValidator(bool valid) : IHtmlValidator
{
    public bool IsValidFragment(string html) => valid;
}
