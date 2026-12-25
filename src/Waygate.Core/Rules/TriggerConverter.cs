using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Waygate.Core.Rules;

public sealed class TriggerConverter : JsonConverter<Trigger>
{
    private static readonly PropertyInfo[] Properties = [.. typeof(Trigger).GetProperties().Where(p => p.CanWrite)];
    private static readonly Trigger Plain = new(Moment.None);

    public override Trigger? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (reader.TokenType == JsonTokenType.String)
        {
            return Enum.TryParse<Moment>(reader.GetString(), true, out var moment) ? Shorten(new Trigger(moment)) : throw new JsonException($"'{reader.GetString()}' is not a trigger.");
        }

        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("A trigger is a name or a list of conditions.");
        }

        var trigger = new Trigger(Moment.None);
        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            var name = reader.GetString();
            reader.Read();
            if (Array.Find(Properties, p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) is not { } property)
            {
                reader.Skip();
                continue;
            }

            if (JsonSerializer.Deserialize(ref reader, property.PropertyType, options) is { } value)
            {
                property.SetValue(trigger, value);
            }
        }

        return Shorten(trigger);
    }

    public override void Write(Utf8JsonWriter writer, Trigger value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(value);
        var told = Properties.Where(p => !IsSame(p.GetValue(value), p.GetValue(Plain))).ToList();
        if (told is [{ Name: nameof(Trigger.When) }])
        {
            writer.WriteStringValue(value.When.ToString());
            return;
        }

        writer.WriteStartObject();
        foreach (var property in told)
        {
            writer.WritePropertyName(JsonNamingPolicy.CamelCase.ConvertName(property.Name));
            JsonSerializer.Serialize(writer, property.GetValue(value), property.PropertyType, options);
        }

        writer.WriteEndObject();
    }

    private static Trigger? Shorten(Trigger trigger) => trigger.When == Moment.None ? null : trigger;

    private static bool IsSame(object? value, object? plain) => value is System.Collections.ICollection { Count: 0 } || Equals(value, plain);
}
