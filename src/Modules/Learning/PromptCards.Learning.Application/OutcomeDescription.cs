using PromptCards.Learning.Contracts;
using PromptCards.Scheduling;

namespace PromptCards.Learning.Application;

internal static class OutcomeDescription
{
    public static string KindOf(PromptPhase phase) =>
        WireName.Of(phase == PromptPhase.Relearning ? PromptPhase.Learning : phase);

    public static PromptOutcomes Describe(OutcomeSet outcomes) =>
        new(Describe(outcomes.Again), Describe(outcomes.Hard), Describe(outcomes.Good), Describe(outcomes.Easy));

    private static PromptOutcome Describe(Outcome outcome) => new(
        outcome.Label,
        KindOf(outcome.State.State),
        (int?)outcome.Delay?.TotalSeconds,
        outcome.DueDay,
        outcome.Next is { } next ? Describe(next) : null);
}
