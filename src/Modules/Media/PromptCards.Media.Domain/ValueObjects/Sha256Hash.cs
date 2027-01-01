using System.Security.Cryptography;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Media.Domain.ValueObjects;

public sealed record Sha256Hash
{
    public const int Length = SHA256.HashSizeInBytes;

    public static readonly Error WrongLengthError = new("media.hash-wrong-length", $"A SHA-256 hash must be {Length} bytes long.");

    private Sha256Hash(IEnumerable<byte> value) => Value = Array.AsReadOnly(value.ToArray());

    public IReadOnlyList<byte> Value { get; }

    public static Result<Sha256Hash> Create(IReadOnlyList<byte> value) => value.Count == Length ? new Sha256Hash(value) : WrongLengthError;

    public bool Equals(Sha256Hash? other) => other is not null && Value.SequenceEqual(other.Value);

    public override int GetHashCode() => Value.Aggregate(0, HashCode.Combine);
}
