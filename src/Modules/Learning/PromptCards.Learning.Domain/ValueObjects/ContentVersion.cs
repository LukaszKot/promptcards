using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record ContentVersion
{
    public static readonly ContentVersion First = new(1);

    public static readonly Error NotPositiveError = new("prompt.content-version-not-positive", "A content version must be 1 or more.");

    private ContentVersion(int value) => Value = value;

    public int Value { get; }

    public static Result<ContentVersion> Create(int value) => value >= 1 ? new ContentVersion(value) : NotPositiveError;

    public ContentVersion Next() => new(Value + 1);
}
