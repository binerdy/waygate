using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace Waygate.Infrastructure.Ai;

internal static class ToolArgument
{
    // Semantic Kernel turns every argument into text, and small models send lists as quoted text or as plain sentences.
    public static object? Restore(AIFunction function, string name, object? value)
    {
        var type = function.UnderlyingMethod?.GetParameters().FirstOrDefault(p => p.Name == name)?.ParameterType;
        if (type is null || value is not string text)
        {
            return value;
        }

        if (type == typeof(bool) || type == typeof(bool?))
        {
            return bool.TryParse(text, out var isOn) ? isOn : value;
        }

        return ItemType(type) is { } item ? List(item, text) : value;
    }

    private static Type? ItemType(Type type) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>) ? type.GetGenericArguments()[0] : null;

    private static JsonArray List(Type item, string text)
    {
        var parsed = Parse(text);
        var parts = parsed is JsonArray list ? [.. list] : new[] { parsed };
        return [.. parts.Where(p => p is not null).Select(p => Item(item, p!.DeepClone()))];
    }

    private static JsonNode Item(Type type, JsonNode node)
    {
        if (type == typeof(string) || type.IsPrimitive || node.GetValueKind() != JsonValueKind.String)
        {
            return node;
        }

        var text = node.GetValue<string>();
        return Parse(text) as JsonObject ?? new JsonObject { [MainProperty(type)] = text };
    }

    private static string MainProperty(Type type) =>
        JsonNamingPolicy.CamelCase.ConvertName(type.GetConstructors(BindingFlags.Public | BindingFlags.Instance)[0].GetParameters()[0].Name!);

    private static JsonNode? Parse(string text)
    {
        try
        {
            var node = JsonNode.Parse(text);
            return node is JsonValue value && value.TryGetValue<string>(out var inner) && inner != text ? Parse(inner) : node;
        }
        catch (JsonException)
        {
            return JsonValue.Create(text);
        }
    }
}
