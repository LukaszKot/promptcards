using PromptCards.Media.Domain.ValueObjects;
using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Media.Domain.Aggregates;

public sealed class MediaFile : AggregateRoot<MediaFileId>
{
    private MediaFile(MediaFileId id, UserId userId, byte[] sha256, string mime, long size, string blobPath, DateTimeOffset createdAt)
        : base(id)
    {
        UserId = userId;
        Sha256 = sha256;
        Mime = mime;
        Size = size;
        BlobPath = blobPath;
        CreatedAt = createdAt;
    }

    public UserId UserId { get; private set; }

    public byte[] Sha256 { get; private set; }

    public string Mime { get; private set; }

    public long Size { get; private set; }

    public string BlobPath { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static MediaFile Create(UserId userId, byte[] sha256, string mime, long size, string blobPath, DateTimeOffset now) =>
        new(MediaFileId.New(), userId, sha256, mime, size, blobPath, now);
}
