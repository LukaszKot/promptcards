using System.Text.Json.Serialization;

namespace PromptCards.Learning.Contracts;

public sealed record PromptOutcome(
    string Label,
    string Result,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? DelaySeconds = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateOnly? DueDay = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PromptOutcomes? Next = null);
