using PromptCards.SharedKernel.Results;

namespace PromptCards.Identity.Domain.ValueObjects;

public sealed record IanaTimeZone
{
    public static readonly IanaTimeZone Utc = new("UTC");

    public static readonly Error UnknownError = new("user.unknown-time-zone", "The time zone isn't a known IANA name.");

    private IanaTimeZone(string name) => Name = name;

    public string Name { get; }

    public static Result<IanaTimeZone> Create(string? name) =>
        !string.IsNullOrEmpty(name) && TimeZoneInfo.TryFindSystemTimeZoneById(name, out var zone) && zone.HasIanaId
            ? new IanaTimeZone(name)
            : UnknownError;

    public override string ToString() => Name;
}
