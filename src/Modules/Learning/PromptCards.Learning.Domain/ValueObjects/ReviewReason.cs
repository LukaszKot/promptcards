using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record ReviewReason
{
    public const int MaxLength = 50;

    public static readonly ReviewReason ContentEdit = new("content-edit");

    public static readonly Error Empty = new("review.empty-reason", "A review reason can't be empty.");

    public static readonly Error TooLong = new("review.reason-too-long", $"A review reason can't be longer than {MaxLength} characters.");

    private ReviewReason(string value) => Value = value;

    public string Value { get; }

    public static Result<ReviewReason> Create(string? value) =>
        string.IsNullOrWhiteSpace(value) ? Empty
        : value.Length > MaxLength ? TooLong
        : new ReviewReason(value);

    public override string ToString() => Value;
}
