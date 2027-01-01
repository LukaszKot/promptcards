using System.Text.Json.Serialization;

namespace PromptCards.Learning.Contracts;

public sealed record StudyPackItem(
    Guid PromptId,
    string Kind,
    PromptOutcomes Outcomes,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? DueAt = null);
