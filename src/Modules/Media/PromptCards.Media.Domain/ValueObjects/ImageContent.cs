using System.Security.Cryptography;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Media.Domain.ValueObjects;

public sealed class ImageContent
{
    public static readonly Error UnsupportedError = new("media.unsupported-type", "An image must be a PNG, JPEG, GIF, WebP or SVG file.");

    public static readonly Error InvalidSvgError = new("media.invalid-svg", "The SVG must be well-formed XML in the SVG namespace, without entities of its own or more than 256 levels of nesting.");

    private ImageContent(ReadOnlyMemory<byte> bytes, MimeType mime, FileSize size, Sha256Hash sha256)
    {
        Bytes = bytes;
        Mime = mime;
        Size = size;
        Sha256 = sha256;
    }

    public ReadOnlyMemory<byte> Bytes { get; }

    public MimeType Mime { get; }

    public FileSize Size { get; }

    public Sha256Hash Sha256 { get; }

    public static Result<ImageContent> Create(ReadOnlyMemory<byte> bytes) => FileSize.Create(bytes.Length).OnSuccess(_ =>
        DetectRasterType(bytes.Span) is { } mime
            ? Describe(bytes, mime)
            : SvgSanitizer.Sanitize(bytes).OnSuccess(svg => Describe(svg, "image/svg+xml")));

    private static Result<ImageContent> Describe(ReadOnlyMemory<byte> bytes, string mime)
    {
        var type = MimeType.Create(mime);
        var size = FileSize.Create(bytes.Length);
        var sha256 = Sha256Hash.Create(SHA256.HashData(bytes.Span));

        return Result.Combine(type, size, sha256).OnSuccess(() => new ImageContent(bytes, type.Value, size.Value, sha256.Value));
    }

    private static string? DetectRasterType(ReadOnlySpan<byte> bytes) =>
        bytes.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]) ? "image/png"
        : bytes.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) ? "image/jpeg"
        : bytes.StartsWith("GIF87a"u8) || bytes.StartsWith("GIF89a"u8) ? "image/gif"
        : bytes.Length >= 12 && bytes.StartsWith("RIFF"u8) && bytes[8..].StartsWith("WEBP"u8) ? "image/webp"
        : null;
}
