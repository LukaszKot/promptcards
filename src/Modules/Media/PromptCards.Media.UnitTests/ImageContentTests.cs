using System.Text;

using PromptCards.Media.Domain.ValueObjects;

namespace PromptCards.Media.UnitTests;

public class ImageContentTests
{
    private const string Png = "89504E470D0A1A0A0000000D49484452";

    [Theory]
    [InlineData(Png, "image/png")]
    [InlineData("FFD8FFE000104A464946", "image/jpeg")]
    [InlineData("474946383761", "image/gif")]
    [InlineData("474946383961", "image/gif")]
    [InlineData("524946461A00000057454250", "image/webp")]
    public void An_image_is_recognised_by_its_signature_and_kept_as_it_is(string hex, string mime)
    {
        var bytes = Convert.FromHexString(hex);

        var image = ImageContent.Create(bytes).Value;

        Assert.Equal(mime, image.Mime.Value);
        Assert.Equal(bytes, image.Bytes.ToArray());
        Assert.Equal(bytes.Length, image.Size.Bytes);
    }

    [Theory]
    [InlineData("just text")]
    [InlineData("RIFF....WAVE")]
    [InlineData("%PDF-1.7")]
    [InlineData("<html xmlns=\"http://www.w3.org/1999/xhtml\"></html>")]
    public void Anything_else_is_refused(string text) =>
        Assert.Equal(ImageContent.UnsupportedError, ImageContent.Create(Encoding.UTF8.GetBytes(text)).Error);

    [Fact]
    public void An_empty_file_is_refused() => Assert.Equal(FileSize.OutOfRangeError, ImageContent.Create(Array.Empty<byte>()).Error);

    [Fact]
    public void A_file_of_exactly_5_MB_is_accepted() => Assert.Equal(FileSize.MaxBytes, ImageContent.Create(PngOf(FileSize.MaxBytes)).Value.Size.Bytes);

    [Fact]
    public void A_file_over_5_MB_is_refused() => Assert.Equal(FileSize.OutOfRangeError, ImageContent.Create(PngOf(FileSize.MaxBytes + 1)).Error);

    [Fact]
    public void The_same_bytes_have_the_same_hash()
    {
        var first = ImageContent.Create(PngOf(100)).Value;

        Assert.Equal(first.Sha256, ImageContent.Create(PngOf(100)).Value.Sha256);
        Assert.NotEqual(first.Sha256, ImageContent.Create(PngOf(101)).Value.Sha256);
    }

    private static byte[] PngOf(long size)
    {
        var bytes = new byte[size];
        Convert.FromHexString(Png).CopyTo(bytes, 0);

        return bytes;
    }
}
