using PromptCards.Media.Domain.ValueObjects;

namespace PromptCards.Media.UnitTests;

public class MediaValueTests
{
    [Fact]
    public void Hashes_with_the_same_bytes_are_equal() =>
        Assert.Equal(Sha256Hash.Create(new byte[32]).Value, Sha256Hash.Create(new byte[32]).Value);

    [Theory]
    [InlineData(31)]
    [InlineData(33)]
    public void A_hash_that_is_not_32_bytes_is_refused(int length) =>
        Assert.Equal(Sha256Hash.WrongLengthError, Sha256Hash.Create(new byte[length]).Error);

    [Theory]
    [InlineData(1)]
    [InlineData(5 * 1024 * 1024)]
    public void A_file_of_up_to_5_MB_is_accepted(long bytes) => Assert.Equal(bytes, FileSize.Create(bytes).Value.Bytes);

    [Theory]
    [InlineData(0)]
    [InlineData((5 * 1024 * 1024) + 1)]
    public void An_empty_file_or_one_over_5_MB_is_refused(long bytes) =>
        Assert.Equal(FileSize.OutOfRangeError, FileSize.Create(bytes).Error);

    [Fact]
    public void A_file_may_fill_the_quota_but_not_pass_it()
    {
        var size = FileSize.Create(10).Value;

        Assert.True(MediaQuota.Check(MediaQuota.MaxBytes - 10, size).IsSuccess);
        Assert.Equal(MediaQuota.ExceededError, MediaQuota.Check(MediaQuota.MaxBytes - 9, size).Error);
    }

    [Fact]
    public void A_type_with_a_subtype_is_accepted() => Assert.Equal("image/png", MimeType.Create("image/png").Value.Value);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("png")]
    public void Text_that_is_not_a_MIME_type_is_refused(string? value) =>
        Assert.Equal(MimeType.InvalidError, MimeType.Create(value).Error);

    [Fact]
    public void A_MIME_type_that_does_not_fit_its_column_is_refused() =>
        Assert.Equal(MimeType.InvalidError, MimeType.Create("image/" + new string('a', MimeType.MaxLength)).Error);
}
