using PromptCards.Scheduling;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record PromptMemory
{
    public static readonly Error StabilityOutOfRangeError = new(
        "prompt.stability-out-of-range", $"Stability must be between {Fsrs6.MinStability} and {Fsrs6.MaxStability} days.");

    public static readonly Error DifficultyOutOfRangeError = new(
        "prompt.difficulty-out-of-range", $"Difficulty must be between {Fsrs6.MinDifficulty} and {Fsrs6.MaxDifficulty}.");

    private PromptMemory(double stability, double difficulty)
    {
        Stability = stability;
        Difficulty = difficulty;
    }

    public double Stability { get; private init; }

    public double Difficulty { get; private init; }

    public static Result<PromptMemory> Create(double stability, double difficulty) =>
        stability is not (>= Fsrs6.MinStability and <= Fsrs6.MaxStability) ? StabilityOutOfRangeError
        : difficulty is not (>= Fsrs6.MinDifficulty and <= Fsrs6.MaxDifficulty) ? DifficultyOutOfRangeError
        : new PromptMemory(stability, difficulty);
}
