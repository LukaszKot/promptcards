using System.Security.Cryptography;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record FirstFieldHash
{
    public const int Length = SHA256.HashSizeInBytes;

    public static readonly Error WrongLengthError = new("card.first-field-hash-wrong-length", $"A first-field hash must be {Length} bytes long.");

    private FirstFieldHash(IEnumerable<byte> value) => Value = Array.AsReadOnly(value.ToArray());

    public IReadOnlyList<byte> Value { get; }

    public static Result<FirstFieldHash> Create(IReadOnlyList<byte> value) => value.Count == Length ? new FirstFieldHash(value) : WrongLengthError;

    public bool Equals(FirstFieldHash? other) => other is not null && Value.SequenceEqual(other.Value);

    public override int GetHashCode() => Value.Aggregate(0, HashCode.Combine);
}
