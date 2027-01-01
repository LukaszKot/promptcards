using PromptCards.SharedKernel.Results;

namespace PromptCards.Identity.Domain.ValueObjects;

public sealed record McpClientId
{
    public static readonly Error EmptyError = new("mcp-client.empty-id", "An MCP client ID can't be empty.");

    private McpClientId(Guid value) => Value = value;

    public Guid Value { get; }

    public static McpClientId New() => new(Guid.CreateVersion7());

    public static Result<McpClientId> Create(Guid value) => value == Guid.Empty ? EmptyError : new McpClientId(value);

    public override string ToString() => Value.ToString();
}
