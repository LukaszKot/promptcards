using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json;

using PromptCards.SharedKernel.Messaging;

namespace PromptCards.Messaging;

internal static class IntegrationEventTypes
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private static readonly MethodInfo EventTypeOfMethod =
        typeof(IntegrationEventTypes).GetMethod(nameof(EventTypeOf), BindingFlags.NonPublic | BindingFlags.Static)!;

    private static readonly ConcurrentDictionary<Type, string> Names = new();

    public static string NameOf(Type eventType) =>
        Names.GetOrAdd(eventType, type => (string)EventTypeOfMethod.MakeGenericMethod(type).Invoke(null, null)!);

    private static string EventTypeOf<TEvent>()
        where TEvent : IIntegrationEvent<TEvent> => TEvent.EventType;
}
