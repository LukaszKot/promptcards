using System.Text;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed class CardContent
{
    public const int MaxFieldBytes = 64 * 1024;

    private readonly ClozeText? _cloze;

    private CardContent(CardType type, CardFields fields, ClozeText? cloze)
    {
        Type = type;
        Fields = fields;
        _cloze = cloze;
    }

    public CardType Type { get; }

    public CardFields Fields { get; }

    public static Result<CardContent> Create(CardType type, CardFields fields)
    {
        var isCloze = type == CardType.Cloze;

        return Result.Combine(
                CheckUse("Front", fields.Front, !isCloze),
                CheckUse("Back", fields.Back, !isCloze),
                CheckUse("Text", fields.Text, isCloze),
                fields.AddReverse && type != CardType.BasicOptionalReverse ? Result.Failure(NotUsed("Add-Reverse")) : Result.Success(),
                CheckLength("Front", fields.Front),
                CheckLength("Back", fields.Back),
                CheckLength("Text", fields.Text),
                CheckLength("Extra", fields.Extra))
            .OnSuccess(() => isCloze
                ? ClozeText.Parse(fields.Text!).OnSuccess(cloze => new CardContent(type, fields, cloze))
                : new CardContent(type, fields, null));
    }

    private static Result CheckUse(string field, string? value, bool used) =>
        string.IsNullOrWhiteSpace(value) == !used ? Result.Success()
        : Result.Failure(used ? new Error(CodeFor(field, "required"), $"{field} is required.") : NotUsed(field));

    private static Result CheckLength(string field, string? value) =>
        Encoding.UTF8.GetByteCount(value ?? "") <= MaxFieldBytes
            ? Result.Success()
            : Result.Failure(new Error(CodeFor(field, "too-long"), $"{field} must be at most 64 KB."));

    private static Error NotUsed(string field) => new(CodeFor(field, "not-used"), $"{field} isn't used by this card type.");

    private static string CodeFor(string field, string problem) => $"card.{field.ToLowerInvariant()}-{problem}";
}
