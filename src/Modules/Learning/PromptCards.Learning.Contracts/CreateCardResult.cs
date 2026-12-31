namespace PromptCards.Learning.Contracts;

public sealed record CreateCardResult(
    string Status,
    Guid? CardId = null,
    IReadOnlyList<PromptReference>? Prompts = null,
    CardProblem? Error = null)
{
    public const string Created = "created";
    public const string Duplicate = "duplicate";
    public const string Invalid = "invalid";
}
