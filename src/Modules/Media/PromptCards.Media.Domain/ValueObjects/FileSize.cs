using PromptCards.SharedKernel.Results;

namespace PromptCards.Media.Domain.ValueObjects;

public sealed record FileSize
{
    public const long MaxBytes = 5 * 1024 * 1024;

    public static readonly Error OutOfRangeError = new("media.size-out-of-range", "A media file must be between 1 byte and 5 MB.");

    private FileSize(long bytes) => Bytes = bytes;

    public long Bytes { get; private init; }

    public static Result<FileSize> Create(long bytes) => bytes is >= 1 and <= MaxBytes ? new FileSize(bytes) : OutOfRangeError;
}
