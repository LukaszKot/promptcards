using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Microsoft.AspNetCore.Mvc;

using PromptCards.Api.Json;

namespace PromptCards.Api.UnitTests;

public class NullItemsModifierTests
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver().WithAddedModifier(NullItemsModifier.RefuseNullItems),
    };

    [Theory]
    [InlineData("""{ "names": ["a", null] }""")]
    [InlineData("""{ "array": [null] }""")]
    [InlineData("""{ "children": [null] }""")]
    [InlineData("""{ "children": [{ "names": [null] }] }""")]
    public void A_null_in_a_list_of_non_nullable_items_is_refused(string json) =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Request>(json, Options));

    [Theory]
    [InlineData("""{ "names": ["a"], "array": ["b"], "children": [{}], "numbers": [1] }""")]
    [InlineData("""{ "names": null }""")]
    [InlineData("""{ "optional": ["a", null] }""")]
    public void Other_lists_are_read(string json) => Assert.NotNull(JsonSerializer.Deserialize<Request>(json, Options));

    [Fact]
    public void Dictionaries_are_left_alone()
    {
        var problem = new ProblemDetails { Status = 400, Extensions = { ["code"] = "test", ["nothing"] = null } };

        var read = JsonSerializer.Deserialize<ProblemDetails>(JsonSerializer.Serialize(problem, Options), Options);

        Assert.Equal("test", read!.Extensions["code"]?.ToString());
    }

    private sealed record Request(
        IReadOnlyList<string>? Names = null,
        string[]? Array = null,
        IReadOnlyList<Request>? Children = null,
        IReadOnlyList<int>? Numbers = null,
        IReadOnlyList<string?>? Optional = null);
}
