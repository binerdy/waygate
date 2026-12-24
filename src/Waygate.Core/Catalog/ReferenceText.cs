using System.Text.RegularExpressions;

namespace Waygate.Core.Catalog;

public static partial class ReferenceText
{
    public const string Unknown = "someone or something unknown";

    public static string Write(string name, string id)
    {
        ArgumentNullException.ThrowIfNull(name);
        return $"@[{name.Replace('[', '(').Replace(']', ')')}]({id})";
    }

    public static IReadOnlyList<string> TargetsIn(string? text) =>
        [.. Reference().Matches(text ?? string.Empty).Select(m => m.Groups["id"].Value).Distinct()];

    public static string Replace(string? text, Func<string, string, string> textFor)
    {
        ArgumentNullException.ThrowIfNull(textFor);
        return Reference().Replace(text ?? string.Empty, m => textFor(m.Groups["id"].Value, m.Groups["name"].Value));
    }

    // While typing, a reference shows only its name.
    public static string ToEditable(string? text) => Reference().Replace(text ?? string.Empty, m => $"@[{m.Groups["name"].Value}]");

    public static string FromEditable(string? text, Func<string, string?> idFor)
    {
        ArgumentNullException.ThrowIfNull(idFor);
        return Editable().Replace(text ?? string.Empty, m => idFor(m.Groups["name"].Value) is { } id ? Write(m.Groups["name"].Value, id) : m.Groups["name"].Value);
    }

    public static IReadOnlyDictionary<string, string> NamesIn(string? text) =>
        Reference().Matches(text ?? string.Empty).DistinctBy(m => m.Groups["name"].Value).ToDictionary(m => m.Groups["name"].Value, m => m.Groups["id"].Value);

    public static string ToPlainText(string? text) => Reference().Replace(text ?? string.Empty, m => m.Groups["name"].Value);

    public static IReadOnlyList<TextPart> Split(string? text)
    {
        var parts = new List<TextPart>();
        var position = 0;
        text ??= string.Empty;
        foreach (var match in Reference().Matches(text).Cast<Match>())
        {
            if (match.Index > position)
            {
                parts.Add(new TextPart(text[position..match.Index], null));
            }

            parts.Add(new TextPart(match.Groups["name"].Value, match.Groups["id"].Value));
            position = match.Index + match.Length;
        }

        if (position < text.Length)
        {
            parts.Add(new TextPart(text[position..], null));
        }

        return parts;
    }

    [GeneratedRegex(@"@\[(?<name>[^\]]*)\]\((?<id>[A-Za-z0-9_\-]+)\)")]
    private static partial Regex Reference();

    [GeneratedRegex(@"@\[(?<name>[^\]]*)\](?!\()")]
    private static partial Regex Editable();
}
