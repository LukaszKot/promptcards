using System.Collections;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace PromptCards.Api.Json;

public static class NullItemsModifier
{
    public static void RefuseNullItems(JsonTypeInfo type)
    {
        if (type.Kind != JsonTypeInfoKind.Object)
        {
            return;
        }

        var lists = type.Properties.Where(property => property.Get is not null && HasNonNullableItems(property)).ToList();
        if (lists.Count > 0)
        {
            type.OnDeserialized += value => Check(value, lists);
        }
    }

    private static void Check(object value, List<JsonPropertyInfo> lists)
    {
        if (lists.Find(list => list.Get!(value) is IEnumerable items && items.Cast<object?>().Contains(null)) is { } invalid)
        {
            throw new JsonException($"'{invalid.Name}' can't contain null.");
        }
    }

    private static bool HasNonNullableItems(JsonPropertyInfo property) =>
        property.PropertyType != typeof(string)
        && property.PropertyType.IsAssignableTo(typeof(IEnumerable))
        && property.AttributeProvider is PropertyInfo declared
        && new NullabilityInfoContext().Create(declared) is
    { ElementType.ReadState: NullabilityState.NotNull } or { GenericTypeArguments: [{ ReadState: NullabilityState.NotNull }] };
}
