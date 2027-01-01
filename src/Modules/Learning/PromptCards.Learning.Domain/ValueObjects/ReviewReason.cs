using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed record ReviewReason
{
    public const int MaxLength = 50;

    public static readonly ReviewReason ContentEdit = new("content-edit");

    public static readonly ReviewReason Leech = new("leech");

    public static readonly Error EmptyError = new("review.empty-reason", "A review reason can't be empty.");

    public static readonly Error TooLongError = new("review.reason-too-long", $"A review reason can't be longer than {MaxLength} characters.");

    private ReviewReason(string value) => Value = value;

    public string Value { get; }

    public static Result<ReviewReason> Create(string? value) =>
        string.IsNullOrWhiteSpace(value) ? EmptyError
        : value.Length > MaxLength ? TooLongError
        : new ReviewReason(value);

    public override string ToString() => Value;
}
