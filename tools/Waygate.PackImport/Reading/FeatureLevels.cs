using System.Text.RegularExpressions;
using Waygate.PackImport.Markup;

namespace Waygate.PackImport.Reading;

internal static partial class FeatureLevels
{
    public static int? InText(string text)
    {
        var match = AtLevel().Match(text.Replace("*", string.Empty, StringComparison.Ordinal));
        return match.Success && Names.Number(match.Groups["level"].Value) is { } level and >= 1 and <= 20 ? level : null;
    }

    public static int? InTable(string name, IReadOnlyList<(int Level, string Name)> table)
    {
        var key = Key(name);
        var found = table.Where(f => AreSame(f.Name, name)).OrderByDescending(f => Key(f.Name) == key).ThenByDescending(f => Key(f.Name).StartsWith(key, StringComparison.Ordinal)).ToList();
        return found.Count > 0 ? found[0].Level : null;
    }

    public static bool AreSame(string first, string second)
    {
        var (a, b) = (Key(first), Key(second));
        return a == b || (Math.Min(a.Length, b.Length) > 4 && (a.StartsWith(b, StringComparison.Ordinal) || b.StartsWith(a, StringComparison.Ordinal)));
    }

    public static string Key(string name) => Names.Slug(Parenthesis().Replace(name, string.Empty)).Replace("-", string.Empty, StringComparison.Ordinal);

    [GeneratedRegex(@"\((?<inside>[^)]*)\)")]
    private static partial Regex Parenthesis();

    [GeneratedRegex(@"\b(?:at|starting at|starting from|beginning at|by|when you (?:reach|choose|adopt|select|take|join|learn)[^.]{0,60}?|once you reach|upon reaching|also at|from|reaching)\s+(?:the\s+)?(?<level>\d{1,2})(?:st|nd|rd|th)[\s-]+level\b", RegexOptions.IgnoreCase)]
    private static partial Regex AtLevel();
}
