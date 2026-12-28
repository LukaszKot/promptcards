using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.Services;

public interface IMarkdownRenderer
{
    Result<string> Render(string markdown);
}
