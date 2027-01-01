using PromptCards.SharedKernel.Results;

namespace PromptCards.Media.Domain.ValueObjects;

public static class MediaQuota
{
    public const long MaxBytes = 1024 * 1024 * 1024;

    public static readonly Error ExceededError = new("media.quota-exceeded", "This image doesn't fit in your 1 GB of media.");

    public static Result<FileSize> Check(long usedBytes, FileSize added) => usedBytes + added.Bytes <= MaxBytes ? added : ExceededError;
}
