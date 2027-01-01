using System.Text;

using PromptCards.Learning.Domain.Services;
using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Domain.ValueObjects;

public sealed class CardContent
{
    public const int MaxFieldBytes = 64 * 1024;

    private const string Divider = "<hr class=\"answer\">\n";

    private static readonly PromptOrdinal Forward = PromptOrdinal.Create(1).Value;
    private static readonly PromptOrdinal Reverse = PromptOrdinal.Create(2).Value;

    private readonly ClozeText? _cloze;

    private CardContent(CardType type, CardFields fields, ClozeText? cloze)
    {
        Type = type;
        Fields = fields;
        _cloze = cloze;
        DuplicateKey = new DuplicateKey(type, fields.HashFirstField(type));
    }

    public CardType Type { get; }

    public CardFields Fields { get; }

    public DuplicateKey DuplicateKey { get; }

    public static Result<CardContent> Create(CardType type, CardFields fields)
    {
        var isCloze = type == CardType.Cloze;

        return Result.Combine(
                CheckUse("Front", fields.Front, !isCloze),
                CheckUse("Back", fields.Back, !isCloze),
                CheckUse("Text", fields.Text, isCloze),
                fields.AddReverse && type != CardType.BasicOptionalReverse ? Result.Failure(NotUsedError("Add-Reverse")) : Result.Success(),
                CheckLength("Front", fields.Front),
                CheckLength("Back", fields.Back),
                CheckLength("Text", fields.Text),
                CheckLength("Extra", fields.Extra))
            .OnSuccess(() => isCloze
                ? ClozeText.Parse(fields.Text!).OnSuccess(cloze => new CardContent(type, fields, cloze))
                : new CardContent(type, fields, null));
    }

    public Result<IReadOnlyList<RenderedPrompt>> Render(IMarkdownRenderer renderer, IHtmlValidator validator)
    {
        var extra = renderer.Render(Fields.Extra ?? "");
        var prompts = GetSides()
            .Select(side => RenderPrompt(side.Ordinal, renderer.Render(side.Question), renderer.Render(side.Answer), extra, validator))
            .ToArray();

        return Result.Combine(prompts).OnSuccess(IReadOnlyList<RenderedPrompt> () => [.. prompts.Select(prompt => prompt.Value)]);
    }

    private static Result CheckUse(string field, string? value, bool used) =>
        string.IsNullOrWhiteSpace(value) == !used ? Result.Success()
        : Result.Failure(used ? new Error(CodeFor(field, "required"), $"{field} is required.") : NotUsedError(field));

    private static Result CheckLength(string field, string? value) =>
        Encoding.UTF8.GetByteCount(value ?? "") <= MaxFieldBytes
            ? Result.Success()
            : Result.Failure(new Error(CodeFor(field, "too-long"), $"{field} must be at most 64 KB."));

    private static Error NotUsedError(string field) => new(CodeFor(field, "not-used"), $"{field} isn't used by this card type.");

    private static string CodeFor(string field, string problem) => $"card.{field.ToLowerInvariant()}-{problem}";

    private IEnumerable<(PromptOrdinal Ordinal, string Question, string Answer)> GetSides()
    {
        if (_cloze is not null)
        {
            return _cloze.Ordinals.Select(ordinal => (ordinal, _cloze.ToQuestion(ordinal), _cloze.ToAnswer(ordinal)));
        }

        var forward = (Forward, Fields.Front!, Fields.Back!);

        return Type == CardType.BasicReverse || Fields.AddReverse
            ? [forward, (Reverse, Fields.Back!, Fields.Front!)]
            : [forward];
    }

    private Result<RenderedPrompt> RenderPrompt(
        PromptOrdinal ordinal, Result<string> question, Result<string> answer, Result<string> extra, IHtmlValidator validator) =>
        Result.Combine(question, answer, extra).OnSuccess(() =>
        {
            var repeatedQuestion = _cloze is null ? question.Value + Divider : "";
            var front = HtmlFragment.Create(question.Value, validator);
            var back = HtmlFragment.Create(repeatedQuestion + answer.Value + extra.Value, validator);

            return Result.Combine(front, back).OnSuccess(() => new RenderedPrompt(ordinal, new PromptContent(front.Value, back.Value)));
        });
}
