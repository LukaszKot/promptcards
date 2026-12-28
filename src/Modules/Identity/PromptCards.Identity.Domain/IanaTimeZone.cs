using PromptCards.SharedKernel.Results;

namespace PromptCards.Identity.Domain;

public sealed record IanaTimeZone
{
    public static readonly IanaTimeZone Utc = new("UTC");

    public static readonly Error Unknown = new("user.unknown-time-zone", "The time zone isn't a known IANA name.");

    private IanaTimeZone(string name) => Name = name;

    public string Name { get; }

    public static Result<IanaTimeZone> Create(string? name) => Unknown;

    public override string ToString() => Name;
}
