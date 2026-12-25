using System.Collections;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Waygate.Core;
using Waygate.Core.Campaigns;

namespace Waygate.Infrastructure.Storage.Disk;

// Files contain only what differs from the defaults, so they stay short enough to edit by hand.
internal static class WaygateYaml
{
    private static readonly JsonSerializerOptions Sparse = Create(JsonUnmappedMemberHandling.Skip);
    private static readonly JsonSerializerOptions Strict = Create(JsonUnmappedMemberHandling.Disallow);

    public static JsonSerializerOptions Quoting { get; } = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static JsonNode ToNode(object value) => JsonSerializer.SerializeToNode(value, value.GetType(), Sparse)!;

    public static Document ToDocument(YamlText text, Type type, out string? unknown)
    {
        unknown = null;
        if (text.Root is not JsonObject root)
        {
            throw new UnreadableFileException("The file is empty or does not contain fields like \"name: …\".", 1);
        }

        if (type == typeof(CampaignInfo))
        {
            // Older campaigns could forbid real dice.
            root.Remove("allowsPhysicalDice");
        }

        try
        {
            return (Document)root.Deserialize(type, Strict)!;
        }
        catch (JsonException strict)
        {
            try
            {
                // A field from another version must not cost the whole file.
                var document = (Document)root.Deserialize(type, Sparse)!;
                unknown = strict.Path;
                return document;
            }
            catch (JsonException exception)
            {
                throw new UnreadableFileException(Explain(exception), text.LineOf(exception.Path));
            }
        }
    }

    public static T To<T>(JsonNode node, Func<string?, int?> lineOf)
    {
        try
        {
            return node.Deserialize<T>(Sparse) ?? throw new UnreadableFileException("The file is empty.", 1);
        }
        catch (JsonException exception)
        {
            throw new UnreadableFileException(Explain(exception), lineOf(exception.Path));
        }
    }

    private static string Explain(JsonException exception)
    {
        var field = exception.Path is { Length: > 2 } path ? path[2..] : string.Empty;
        return exception.Message.Contains("missing required", StringComparison.Ordinal)
            ? $"Something is missing: {exception.Message[(exception.Message.LastIndexOf(':', StringComparison.Ordinal) + 1)..].Trim()}"
            : $"The value of \"{field}\" does not fit.";
    }

    private static JsonSerializerOptions Create(JsonUnmappedMemberHandling unknown)
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(LeaveOutDefaults);
        var options = WaygateJson.Configure(new JsonSerializerOptions { TypeInfoResolver = resolver, UnmappedMemberHandling = unknown });
        options.Converters.Add(new LenientText());
        return options;
    }

    private static void LeaveOutDefaults(JsonTypeInfo info)
    {
        if (info.Kind != JsonTypeInfoKind.Object || info.Type.IsAbstract || info.Type.GetConstructor(Type.EmptyTypes) is null)
        {
            return;
        }

        var usual = Activator.CreateInstance(info.Type);
        foreach (var property in info.Properties.Where(p => p.Get is not null))
        {
            var known = property.Get!(usual!);
            property.ShouldSerialize = (_, value) => value is not null && !IsSame(value, known);
        }
    }

    private static bool IsSame(object value, object? known) => value.Equals(known) || (value is not string && value is IEnumerable items && known is IEnumerable none && !items.Cast<object>().Any() && !none.Cast<object>().Any());
}
