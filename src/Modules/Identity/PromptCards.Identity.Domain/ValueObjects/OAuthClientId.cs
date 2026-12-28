using PromptCards.SharedKernel.Results;

namespace PromptCards.Identity.Domain.ValueObjects;

public sealed record OAuthClientId
{
    public const int MaxLength = 512;

    public static readonly Error Empty = new("oauth-client.empty-id", "An OAuth client ID can't be empty.");

    public static readonly Error TooLong = new("oauth-client.id-too-long", $"An OAuth client ID can't be longer than {MaxLength} characters.");

    private OAuthClientId(string value) => Value = value;

    public string Value { get; }

    public static Result<OAuthClientId> Create(string? value) =>
        string.IsNullOrWhiteSpace(value) ? Empty
        : value.Length > MaxLength ? TooLong
        : new OAuthClientId(value);

    public override string ToString() => Value;
}
