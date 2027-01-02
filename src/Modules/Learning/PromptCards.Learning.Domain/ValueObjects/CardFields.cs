using System.Security.Cryptography;
using System.Text;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record CardFields
{
    public string? Front { get; init; }

    public string? Back { get; init; }

    public string? Text { get; init; }

    public string? Extra { get; init; }

    public bool AddReverse { get; init; }

    public string ToSearchText() => string.Join('\n', new[] { Front, Back, Text, Extra }.Where(field => !string.IsNullOrWhiteSpace(field)));

    public FirstFieldHash HashFirstField(CardType type)
    {
        var firstField = (type == CardType.Cloze ? Text : Front) ?? "";
        var words = firstField.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        return FirstFieldHash.Create(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join(' ', words).ToUpperInvariant()))).Value;
    }
}
