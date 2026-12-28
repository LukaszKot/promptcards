using PromptCards.SharedKernel.Results;

namespace PromptCards.Media.Domain.ValueObjects;

public sealed record MediaFileId
{
    public static readonly Error Empty = new("media.empty-id", "A media file ID can't be empty.");

    private MediaFileId(Guid value) => Value = value;

    public Guid Value { get; }

    public static MediaFileId New() => new(Guid.CreateVersion7());

    public static Result<MediaFileId> Create(Guid value) => value == Guid.Empty ? Empty : new MediaFileId(value);

    public override string ToString() => Value.ToString();
}
