using PromptCards.SharedKernel.Results;

namespace PromptCards.Identity.Domain.ValueObjects;

public sealed record McpClientName
{
    public const int MaxLength = 256;

    public static readonly Error EmptyError = new("mcp-client.empty-name", "An MCP client name can't be empty.");

    public static readonly Error TooLongError = new("mcp-client.name-too-long", $"An MCP client name can't be longer than {MaxLength} characters.");

    private McpClientName(string value) => Value = value;

    public string Value { get; }

    public static Result<McpClientName> Create(string? value) =>
        string.IsNullOrWhiteSpace(value) ? EmptyError
        : value.Length > MaxLength ? TooLongError
        : new McpClientName(value);

    public override string ToString() => Value;
}
