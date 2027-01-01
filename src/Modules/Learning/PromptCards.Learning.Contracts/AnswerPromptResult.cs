using System.Text.Json.Serialization;

namespace PromptCards.Learning.Contracts;

public sealed record AnswerPromptResult(
    Guid ClientEventId,
    string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PromptOutcomes? NewOutcomes = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AnswerProblem? Error = null)
{
    public const string Applied = "applied";
    public const string Duplicate = "duplicate";
    public const string Stale = "stale";
    public const string Deleted = "deleted";
    public const string Invalid = "invalid";
}
