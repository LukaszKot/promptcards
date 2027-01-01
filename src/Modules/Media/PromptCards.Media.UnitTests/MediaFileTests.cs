using PromptCards.Media.Domain.Aggregates;
using PromptCards.Media.Domain.ValueObjects;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Media.UnitTests;

public class MediaFileTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly MediaFile _media = MediaFile.Create(new UserId(Guid.NewGuid()), ImageContent.Create("GIF89a"u8.ToArray()).Value, Now);

    [Fact]
    public void A_file_expires_30_days_after_its_upload()
    {
        Assert.False(_media.IsExpired(Now.AddDays(30).AddTicks(-1)));
        Assert.True(_media.IsExpired(Now.AddDays(30)));
    }

    [Fact]
    public void Uploading_again_restarts_the_30_days()
    {
        _media.UploadAgain(Now.AddDays(29));

        Assert.False(_media.IsExpired(Now.AddDays(58)));
        Assert.True(_media.IsExpired(Now.AddDays(59)));
    }

    [Fact]
    public void The_blob_is_named_after_the_file_and_not_the_user()
    {
        Assert.Equal(_media.Id.ToString(), _media.BlobPath.Value);
        Assert.DoesNotContain(_media.UserId.Value.ToString(), _media.BlobPath.Value);
    }
}
