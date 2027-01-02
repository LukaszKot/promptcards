using System.Buffers.Text;
using System.Text.Json;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Learning.Application.Search;

internal sealed record SearchCursor(
    SearchMode Mode, SearchSort Sort, SearchDirection Direction, DateTimeOffset SearchedAt, JsonElement Key, Guid Id)
{
    public static readonly Error InvalidError = new(
        "search.invalid-cursor", "The cursor isn't valid for this search. Start again from the first page.");

    public static Result<SearchCursor> Decode(string value, SearchMode mode, SearchSort sort, SearchDirection direction, DateTimeOffset now)
    {
        try
        {
            return JsonSerializer.Deserialize<SearchCursor>(Base64Url.DecodeFromChars(value)) is { } cursor
                && (cursor.Mode, cursor.Sort, cursor.Direction) == (mode, sort, direction)
                && cursor.SearchedAt > DateTimeOffset.UnixEpoch
                && cursor.SearchedAt <= now
                && cursor.HasValidKey()
                ? cursor
                : InvalidError;
        }
        catch (Exception exception) when (exception is FormatException or JsonException)
        {
            return InvalidError;
        }
    }

    public string Encode() => Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(this));

    private bool HasValidKey() => Sort is SearchSort.Created or SearchSort.Updated or SearchSort.Due
        ? Key.ValueKind == JsonValueKind.String && Key.TryGetDateTimeOffset(out _)
        : Key.ValueKind == JsonValueKind.Number && Key.TryGetDouble(out var number) && double.IsFinite(number);
}
