using System.Text.RegularExpressions;

namespace Waygate.Infrastructure.Ai;

internal static partial class TextSearch
{
    private const int NameWeight = 10;
    private const int TextWeight = 2;

    public static IReadOnlyList<string> Words(string? query) => [.. Word().Matches(query ?? string.Empty).Select(m => m.Value).Distinct(StringComparer.OrdinalIgnoreCase)];

    public static int Score(IReadOnlyList<string> words, string name, string text)
    {
        var score = 0;
        var isComplete = true;
        foreach (var word in words)
        {
            if (name.Contains(word, StringComparison.OrdinalIgnoreCase))
            {
                score += NameWeight;
            }
            else if (text.Contains(word, StringComparison.OrdinalIgnoreCase))
            {
                score += TextWeight;
            }
            else
            {
                isComplete = false;
            }
        }

        return score + (isComplete ? NameWeight : 0) + (name.Equals(string.Join(' ', words), StringComparison.OrdinalIgnoreCase) ? NameWeight * 10 : 0);
    }

    public static string Extract(string text, IReadOnlyList<string> words, int length)
    {
        var plain = Spaces().Replace(text, " ").Trim();
        if (plain.Length <= length)
        {
            return plain;
        }

        var first = words.Select(w => plain.IndexOf(w, StringComparison.OrdinalIgnoreCase)).Where(i => i >= 0).DefaultIfEmpty(0).Min();
        var start = first < length / 2 ? 0 : Math.Min(first - (length / 4), plain.Length - length);
        return $"{(start > 0 ? "…" : string.Empty)}{plain.Substring(start, length)}{(start + length < plain.Length ? "…" : string.Empty)}";
    }

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex Word();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
