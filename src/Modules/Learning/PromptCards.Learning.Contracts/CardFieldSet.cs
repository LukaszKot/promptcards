namespace PromptCards.Learning.Contracts;

public sealed record CardFieldSet(
    string? Front = null,
    string? Back = null,
    string? Text = null,
    string? Extra = null,
    bool AddReverse = false);
