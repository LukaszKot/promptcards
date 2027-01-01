namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record PromptOverrides
{
    public static readonly PromptOverrides None = new() { Suspended = false, BuriedUntil = null, Flag = PromptFlag.None };

    public required bool Suspended { get; init; }

    public required DateTimeOffset? BuriedUntil { get; init; }

    public required PromptFlag Flag { get; init; }

    public PromptOverrides Repeat(PromptOverrides before, PromptOverrides after) => new()
    {
        Suspended = before.Suspended == after.Suspended ? Suspended : after.Suspended,
        BuriedUntil = before.BuriedUntil == after.BuriedUntil ? BuriedUntil : after.BuriedUntil,
        Flag = before.Flag == after.Flag ? Flag : after.Flag,
    };
}
