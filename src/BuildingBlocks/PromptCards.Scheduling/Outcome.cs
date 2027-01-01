namespace PromptCards.Scheduling;

public sealed record Outcome(PromptState State, string Label, TimeSpan? Delay, DateOnly? DueDay, OutcomeSet? Next);
