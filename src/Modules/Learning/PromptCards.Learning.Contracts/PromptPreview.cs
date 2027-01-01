namespace PromptCards.Learning.Contracts;

public sealed record PromptPreview(int Ordinal, string Question, string Answer, string Change)
{
    public const string Created = "created";
    public const string Reset = "reset";
    public const string Unchanged = "unchanged";
}
