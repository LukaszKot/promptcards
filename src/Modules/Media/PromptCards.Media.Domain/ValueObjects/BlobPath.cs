using PromptCards.SharedKernel.Results;

namespace PromptCards.Media.Domain.ValueObjects;

public sealed record BlobPath
{
    public const int MaxLength = 400;

    public static readonly Error EmptyError = new("media.empty-blob-path", "A blob path can't be empty.");

    public static readonly Error TooLongError = new("media.blob-path-too-long", $"A blob path can't be longer than {MaxLength} characters.");

    private BlobPath(string value) => Value = value;

    public string Value { get; }

    public static BlobPath For(MediaFileId id) => new(id.ToString());

    public static Result<BlobPath> Create(string? value) =>
        string.IsNullOrWhiteSpace(value) ? EmptyError
        : value.Length > MaxLength ? TooLongError
        : new BlobPath(value);

    public override string ToString() => Value;
}
