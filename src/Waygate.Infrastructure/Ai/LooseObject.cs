using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Waygate.Infrastructure.Ai;

// Reads JSON whose names and texts may stand in Gemma's own quotation marks or in none, and Python arguments.
internal static class LooseObject
{
    private const string Quote = "<|\"|>";

    public static int Read(string text, out IReadOnlyDictionary<string, string>? values)
    {
        values = null;
        var json = new StringBuilder();
        var depth = 0;
        var position = 0;
        do
        {
            var symbol = position < text.Length ? text[position] : '\0';
            if (symbol == '\0')
            {
                return 0;
            }

            if (symbol is '"' or '\'' or '<')
            {
                position = Quoted(text, position, json);
                continue;
            }

            if (char.IsLetterOrDigit(symbol) || symbol is '-' or '_')
            {
                position = Bare(text, position, json);
                continue;
            }

            depth += symbol is '{' or '[' or '(' ? 1 : 0;
            depth -= symbol is '}' or ']' or ')' ? 1 : 0;
            json.Append(symbol switch { '(' => '{', ')' => '}', '=' => ':', _ => symbol });
            position++;
        }
        while (depth > 0);

        values = Values(json.ToString());
        return position;
    }

    private static int Quoted(string text, int start, StringBuilder json)
    {
        var quote = text[start..].StartsWith(Quote, StringComparison.Ordinal) ? Quote : text[start].ToString();
        var from = start + quote.Length;
        var end = from;
        while (end < text.Length && !IsEnd(text, end, quote))
        {
            end += quote != Quote && text[end] == '\\' ? 2 : 1;
        }

        end = Math.Min(end, text.Length);
        json.Append(JsonSerializer.Serialize(quote == Quote ? text[from..end] : Unescape(text[from..end])));
        return Math.Min(end + quote.Length, text.Length);
    }

    // An apostrophe inside a text is not followed by a separator.
    private static bool IsEnd(string text, int position, string quote) =>
        text[position..].StartsWith(quote, StringComparison.Ordinal) && text[(position + quote.Length)..].TrimStart() is [] or [',' or ':' or '=' or ']' or ')' or '}', ..];

    private static string Unescape(string text) =>
        text.Replace("\\n", "\n", StringComparison.Ordinal).Replace("\\\"", "\"", StringComparison.Ordinal).Replace("\\'", "'", StringComparison.Ordinal).Replace("\\\\", "\\", StringComparison.Ordinal);

    private static int Bare(string text, int start, StringBuilder json)
    {
        var end = start;
        while (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] is '-' or '_' or '.'))
        {
            end++;
        }

        var word = text[start..end];
        var isValue = word is "true" or "false" or "null" || word.All(c => char.IsDigit(c) || c is '-' or '.');
        json.Append(isValue ? word : JsonSerializer.Serialize(word));
        return end;
    }

    private static Dictionary<string, string>? Values(string json)
    {
        try
        {
            return (JsonNode.Parse(json) as JsonObject)?
                .Where(p => p.Value is not null)
                .ToDictionary(p => p.Key, p => p.Value!.GetValueKind() == JsonValueKind.String ? p.Value.GetValue<string>() : p.Value.ToJsonString());
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
