using PromptCards.Learning.Contracts;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Application;

internal static class CardInput
{
    public static readonly Error UnknownTypeError = new(
        "card.unknown-type", $"The card type must be one of: {string.Join(", ", Enum.GetValues<CardType>().Select(WireName.Of))}.");

    public static Result<CardType> ParseType(string? type) =>
        Enum.GetValues<CardType>().Where(value => WireName.Of(value) == type).Cast<CardType?>().SingleOrDefault() is { } known
            ? known
            : UnknownTypeError;

    public static Result<CardContent> ParseContent(string? type, CardFieldSet? fields) =>
        ParseType(type).OnSuccess(known => CardContent.Create(known, ToFields(fields)));

    public static CardFields ToFields(CardFieldSet? fields) => new()
    {
        Front = NullIfBlank(fields?.Front),
        Back = NullIfBlank(fields?.Back),
        Text = NullIfBlank(fields?.Text),
        Extra = NullIfBlank(fields?.Extra),
        AddReverse = fields?.AddReverse ?? false,
    };

    public static Result<List<Tag>> ParseTags(IReadOnlyList<string>? tags)
    {
        var parsed = (tags ?? []).Select(Tag.Create).ToArray();

        return Result.Combine(parsed).OnSuccess(() => parsed.Select(tag => tag.Value).ToList());
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
