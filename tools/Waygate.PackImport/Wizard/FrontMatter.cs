using System.Text.RegularExpressions;

namespace Waygate.PackImport.Wizard;

// Reads the top-level scalars only; everything nested stays in Raw for the few places that need it.
internal sealed partial record FrontMatter(IReadOnlyDictionary<string, string> Values, string Raw)
{
    public string this[string key] => this.Values.TryGetValue(key, out var value) ? value : string.Empty;

    public static (FrontMatter Meta, string Body) Split(string source)
    {
        var text = source.ReplaceLineEndings("\n").TrimStart('\uFEFF');
        var match = Block().Match(text);
        if (!match.Success)
        {
            return (new FrontMatter(new Dictionary<string, string>(), string.Empty), text);
        }

        var raw = match.Groups["yaml"].Value;
        var values = Scalar().Matches(raw)
            .GroupBy(m => m.Groups["key"].Value)
            .ToDictionary(g => g.Key, g => Unquoted(g.First().Groups["value"].Value));
        return (new FrontMatter(values, raw), text[match.Length..]);
    }

    public static string Unquoted(string value)
    {
        var text = value.Trim();
        if (text.Length >= 2 && text[0] == '\'' && text[^1] == '\'')
        {
            return text[1..^1].Replace("''", "'", StringComparison.Ordinal);
        }

        return text.Length >= 2 && text[0] == '"' && text[^1] == '"' ? text[1..^1].Replace("\\\"", "\"", StringComparison.Ordinal) : text;
    }

    [GeneratedRegex(@"\A---\n(?<yaml>.*?)\n---\n", RegexOptions.Singleline)]
    private static partial Regex Block();

    [GeneratedRegex(@"^(?<key>\w+): *(?<value>\S.*(?:\n {2,}(?![\w-]+:|- )\S.*)*)$", RegexOptions.Multiline)]
    private static partial Regex Scalar();
}
