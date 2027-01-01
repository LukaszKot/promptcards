using System.Net.Http.Headers;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Media.Domain.ValueObjects;

public sealed record MimeType
{
    public const int MaxLength = 100;

    public static readonly Error InvalidError = new("media.invalid-mime-type", $"A MIME type must look like image/png and have at most {MaxLength} characters.");

    private MimeType(string value) => Value = value;

    public string Value { get; }

    public static Result<MimeType> Create(string? value) =>
        value?.Length <= MaxLength && MediaTypeHeaderValue.TryParse(value, out _) ? new MimeType(value) : InvalidError;

    public override string ToString() => Value;
}
