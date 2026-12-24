using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Waygate.Infrastructure.Storage.Disk;

internal sealed partial class YamlReader
{
    private const int Deepest = 40;
    private const int Most = 400_000;

    private readonly Dictionary<string, int> lines = [];
    private int count;

    public static YamlText Read(string text)
    {
        var stream = new YamlStream();
        try
        {
            using var reader = new StringReader(text);
            stream.Load(reader);
        }
        catch (YamlException exception)
        {
            throw Explain(exception, text);
        }

        var converter = new YamlReader();
        var root = stream.Documents.Count == 0 ? null : converter.Convert(stream.Documents[0].RootNode, "$", 0);
        return new YamlText(root, converter.lines);
    }

    // The parser often notices a tab only one line later or reports where the surrounding part began.
    private static UnreadableFileException Explain(YamlException exception, string text)
    {
        var tab = text.Split('\n').Index().Where(l => Tab().IsMatch(l.Item)).Select(l => l.Index + 1).FirstOrDefault();
        return tab > 0
            ? new UnreadableFileException("Use spaces instead of tabs at the beginning of a line.", tab)
            : new UnreadableFileException((exception.InnerException ?? exception).Message, (int)exception.Start.Line);
    }

    private static JsonValue? Scalar(YamlScalarNode scalar)
    {
        var value = scalar.Value ?? string.Empty;
        if (scalar.Style != ScalarStyle.Plain)
        {
            return JsonValue.Create(value);
        }

        return value switch
        {
            "" or "~" or "null" => null,
            "true" => JsonValue.Create(true),
            "false" => JsonValue.Create(false),
            _ when Whole().IsMatch(value) && long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var whole) => JsonValue.Create(whole),
            _ when Fraction().IsMatch(value) && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number) => JsonValue.Create(number),
            _ => JsonValue.Create(value),
        };
    }

    [GeneratedRegex(@"^ *\t")]
    private static partial Regex Tab();

    [GeneratedRegex("^-?(0|[1-9][0-9]*)$")]
    private static partial Regex Whole();

    [GeneratedRegex(@"^-?(0|[1-9][0-9]*)(\.[0-9]+)?([eE][-+]?[0-9]+)?$")]
    private static partial Regex Fraction();

    private JsonNode? Convert(YamlNode node, string path, int depth)
    {
        // A small file can describe an endless one by repeating parts of itself.
        if (depth > Deepest || ++this.count > Most)
        {
            throw new UnreadableFileException("The file is nested too deeply or is too large.", (int)node.Start.Line);
        }

        this.lines[path] = (int)node.Start.Line;
        switch (node)
        {
            case YamlMappingNode map:
                var fields = new JsonObject();
                foreach (var (key, value) in map.Children)
                {
                    var name = (key as YamlScalarNode)?.Value ?? throw new UnreadableFileException("A field name is missing.", (int)key.Start.Line);
                    fields[name] = this.Convert(value, $"{path}.{name}", depth + 1);
                }

                return fields;
            case YamlSequenceNode list:
                var items = new JsonArray();
                foreach (var (index, item) in list.Children.Index())
                {
                    items.Add(this.Convert(item, string.Create(CultureInfo.InvariantCulture, $"{path}[{index}]"), depth + 1));
                }

                return items;
            default:
                return Scalar((YamlScalarNode)node);
        }
    }
}
