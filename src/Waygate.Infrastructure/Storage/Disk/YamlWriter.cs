using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Waygate.Infrastructure.Storage.Disk;

// Writes for people: long texts as blocks, small things on one line, and a name next to every id.
internal sealed partial class YamlWriter(Func<string, string?> nameOf)
{
    private const int LongText = 80;
    private const int LongLine = 100;
    private const int SmallObject = 4;
    private const int ShortObject = 60;

    private readonly StringBuilder text = new();

    public static string Write(JsonNode node, Func<string, string?> nameOf)
    {
        var writer = new YamlWriter(nameOf);
        switch (node)
        {
            case JsonObject { Count: > 0 } map: writer.Map(map, 0, false); break;
            case JsonArray { Count: > 0 } list: writer.List(list, 0); break;
            default: writer.text.Append(Flow(node)).Append('\n'); break;
        }

        return writer.text.ToString();
    }

    private static string Quote(string value) => JsonSerializer.Serialize(value, WaygateYaml.Quoting);

    private static string Scalar(string value) => Plain().IsMatch(value) && !Reserved().IsMatch(value) && !value.Contains(": ", StringComparison.Ordinal) && !value.Contains(" #", StringComparison.Ordinal) ? value : Quote(value);

    // Anything a block could not give back exactly stays in quotes.
    private static bool FitsBlock(string value) =>
        (value.Contains('\n', StringComparison.Ordinal) || value.Length > LongText)
        && value.Trim().Length > 0 && !char.IsWhiteSpace(value[0])
        && !Unprintable().IsMatch(value)
        && !BlankButNotEmpty().IsMatch(value);

    private static bool IsText(JsonNode? node, out string value)
    {
        value = string.Empty;
        return node is JsonValue scalar && scalar.TryGetValue(out value!);
    }

    private static string Flow(JsonNode? node) => node switch
    {
        null => "null",
        JsonObject map => map.Count == 0 ? "{}" : $"{{ {string.Join(", ", map.Select(p => $"{FlowText(p.Key)}: {Flow(p.Value)}"))} }}",
        JsonArray list => $"[{string.Join(", ", list.Select(Flow))}]",
        _ when IsText(node, out var words) => node.Parent is JsonObject or JsonArray ? FlowText(words) : Scalar(words),
        _ => string.Create(CultureInfo.InvariantCulture, $"{node.ToJsonString()}"),
    };

    private static string FlowText(string value) => value.AsSpan().IndexOfAny(",[]{}") >= 0 ? Quote(value) : Scalar(value);

    [GeneratedRegex(@"^[\p{L}\p{N}_(/.“„«][^\x00-\x1F\x7F\u0085\u2028\u2029\uFEFF]*(?<![\s:])$")]
    private static partial Regex Plain();

    // Everything another reader could take for a number, a date or yes and no.
    [GeneratedRegex(@"^(\d[\d_]*(\.\d*)?(e[-+]?\d+)?|\.\d+(e[-+]?\d+)?|0[xob][\da-f_]+|\d{4}-\d\d?-\d\d?([t ].*)?|\d+(:\d+)+(\.\d*)?|\.?(nan|inf)|true|false|yes|no|on|off|null)$", RegexOptions.IgnoreCase)]
    private static partial Regex Reserved();

    [GeneratedRegex(@"[\x00-\x08\x0B-\x1F\x7F\u0085\u2028\u2029\uFEFF]")]
    private static partial Regex Unprintable();

    [GeneratedRegex(@"^[ \t]+$", RegexOptions.Multiline)]
    private static partial Regex BlankButNotEmpty();

    private void Map(JsonObject map, int depth, bool isStarted)
    {
        foreach (var (key, value) in map)
        {
            if (!isStarted)
            {
                this.Indent(depth);
            }

            isStarted = false;
            this.text.Append(Scalar(key)).Append(':');
            var about = nameOf(key) is { } name ? $" # {name}" : string.Empty;
            this.Value(value, depth, key == "id", about);
        }
    }

    private void List(JsonArray list, int depth)
    {
        foreach (var item in list)
        {
            this.Indent(depth);
            this.text.Append('-');
            if (item is JsonObject { Count: > 0 } map && !this.IsSmall(map))
            {
                this.text.Append(' ');
                this.Map(map, depth + 1, true);
            }
            else
            {
                this.Value(item, depth, false, string.Empty);
            }
        }
    }

    private void Value(JsonNode? value, int depth, bool isOwnId, string about)
    {
        switch (value)
        {
            case JsonObject { Count: > 0 } map when !this.IsSmall(map):
                this.text.Append(about).Append('\n');
                this.Map(map, depth + 1, false);
                break;
            case JsonArray { Count: > 0 } list when !this.IsShort(list):
                this.text.Append(about).Append('\n');
                this.List(list, depth + 1);
                break;
            case not null when IsText(value, out var words) && FitsBlock(words):
                this.Block(words, depth + 1);
                break;
            default:
                var name = !isOwnId && IsText(value, out var id) ? nameOf(id) : null;
                this.text.Append(' ').Append(Flow(value)).Append(name is null ? about : $" # {name.ReplaceLineEndings(" ")}").Append('\n');
                break;
        }
    }

    private void Block(string value, int depth)
    {
        var body = value.TrimEnd('\n');
        var ending = (value.Length - body.Length) switch { 0 => "-", 1 => string.Empty, _ => "+" };
        this.text.Append(" |").Append(ending).Append('\n');
        foreach (var line in body.Split('\n'))
        {
            if (line.Length > 0)
            {
                this.Indent(depth);
                this.text.Append(line);
            }

            this.text.Append('\n');
        }

        this.text.Append('\n', Math.Max(0, value.Length - body.Length - 1));
    }

    private bool IsSmall(JsonObject map) => map.Count <= SmallObject && map.All(p => this.FitsLine(p.Value)) && Flow(map).Length <= ShortObject;

    private bool IsShort(JsonArray list) => list.All(this.FitsLine) && Flow(list).Length <= LongLine;

    // What gets a name next to it needs its own line.
    private bool FitsLine(JsonNode? value) => value is null || (value is JsonValue && !(IsText(value, out var words) && (words.Contains('\n', StringComparison.Ordinal) || nameOf(words) is not null)));

    private void Indent(int depth) => this.text.Append(' ', depth * 2);
}
