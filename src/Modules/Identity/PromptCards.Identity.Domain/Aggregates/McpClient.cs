using PromptCards.Identity.Domain.ValueObjects;
using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Identity.Domain.Aggregates;

public sealed class McpClient : AggregateRoot<McpClientId>
{
    private McpClient(McpClientId id, UserId userId, OAuthClientId clientId, string? name, DateTimeOffset lastUsedAt)
        : base(id)
    {
        UserId = userId;
        ClientId = clientId;
        Name = name;
        LastUsedAt = lastUsedAt;
    }

    public UserId UserId { get; private set; }

    public OAuthClientId ClientId { get; private set; }

    public string? Name { get; private set; }

    public DateTimeOffset LastUsedAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public static McpClient Create(UserId userId, OAuthClientId clientId, string? name, DateTimeOffset now) =>
        new(McpClientId.New(), userId, clientId, name, now);
}
