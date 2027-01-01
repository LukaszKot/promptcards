using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.Entities;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record CardEdit(
    IReadOnlyList<Prompt> Reset, IReadOnlyList<Prompt> Created, IReadOnlyList<Prompt> Removed, IReadOnlyList<ReviewEvent> ResetEvents);
