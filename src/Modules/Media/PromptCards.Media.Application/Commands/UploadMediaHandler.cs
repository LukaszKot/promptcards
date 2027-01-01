using Mediator;

using Microsoft.EntityFrameworkCore;

using PromptCards.Media.Contracts;
using PromptCards.Media.Domain.Aggregates;
using PromptCards.Media.Domain.ValueObjects;
using PromptCards.SharedKernel.Results;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Media.Application.Commands;

public sealed class UploadMediaHandler(IMediaDbContext db, IMediaStorage storage, UserContext user, TimeProvider timeProvider)
    : ICommandHandler<UploadMediaCommand, Result<UploadedMedia>>
{
    public async ValueTask<Result<UploadedMedia>> Handle(UploadMediaCommand command, CancellationToken cancellationToken)
    {
        var image = await FileSize.Create(command.Content.Length)
            .OnSuccessAsync(size => ReadAsync(command.Content, size, cancellationToken));

        return await image.OnSuccessAsync(content => FindOrStoreAsync(content, cancellationToken))
            .OnSuccess(media => new UploadedMedia(media.Id.Value, $"![](media:{media.Id})"));
    }

    private static async Task<Result<ImageContent>> ReadAsync(Stream content, FileSize size, CancellationToken cancellationToken)
    {
        var bytes = new byte[size.Bytes];
        await content.ReadExactlyAsync(bytes, cancellationToken);

        return ImageContent.Create(bytes);
    }

    private async Task<Result<MediaFile>> FindOrStoreAsync(ImageContent image, CancellationToken cancellationToken) =>
        await db.MediaFiles.SingleOrDefaultAsync(media => media.Sha256 == image.Sha256, cancellationToken) is { } existing
            ? UploadAgain(existing)
            : await MediaQuota.Check(await db.MediaFiles.SumAsync(media => media.Size.Bytes, cancellationToken), image.Size)
                .OnSuccessAsync(_ => StoreAsync(image, cancellationToken));

    private MediaFile UploadAgain(MediaFile media)
    {
        media.UploadAgain(timeProvider.GetUtcNow());

        return media;
    }

    private async Task<Result<MediaFile>> StoreAsync(ImageContent image, CancellationToken cancellationToken)
    {
        var media = MediaFile.Create(user.Id, image, timeProvider.GetUtcNow());
        await storage.UploadAsync(media.BlobPath, image, cancellationToken);
        db.MediaFiles.Add(media);

        return media;
    }
}
