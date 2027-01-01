using PromptCards.Media.Domain.ValueObjects;
using PromptCards.SharedKernel.Domain;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Media.Domain.Aggregates;

public sealed class MediaFile : AggregateRoot<MediaFileId>
{
    private static readonly TimeSpan UnreferencedLifetime = TimeSpan.FromDays(30);

    private MediaFile(MediaFileId id, UserId userId, Sha256Hash sha256, MimeType mime, BlobPath blobPath, DateTimeOffset createdAt)
        : base(id)
    {
        UserId = userId;
        Sha256 = sha256;
        Mime = mime;
        BlobPath = blobPath;
        CreatedAt = createdAt;
    }

    public UserId UserId { get; private set; }

    public Sha256Hash Sha256 { get; private set; }

    public MimeType Mime { get; private set; }

    public FileSize Size { get; private set; } = null!;

    public BlobPath BlobPath { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? UnreferencedSince { get; private set; }

    public static MediaFile Create(UserId userId, ImageContent image, DateTimeOffset now)
    {
        var id = MediaFileId.New();

        return new(id, userId, image.Sha256, image.Mime, BlobPath.For(id), now) { Size = image.Size, UnreferencedSince = now };
    }

    public void UploadAgain(DateTimeOffset now)
    {
        if (UnreferencedSince is not null)
        {
            UnreferencedSince = now;
        }
    }

    public bool IsExpired(DateTimeOffset now) => UnreferencedSince <= now - UnreferencedLifetime;
}
