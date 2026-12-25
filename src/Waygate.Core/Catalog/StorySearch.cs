using System.Globalization;
using System.Text.RegularExpressions;

namespace Waygate.Core.Catalog;

public sealed partial class StorySearch(string? query)
{
    private const CompareOptions Loose = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

    private static readonly CompareInfo Letters = CultureInfo.InvariantCulture.CompareInfo;

    private readonly string[] words = (query ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    public bool IsEmpty => this.words.Length == 0;

    public bool Matches(params IEnumerable<string?> texts)
    {
        if (this.IsEmpty)
        {
            return true;
        }

        var plain = texts.Select(ReferenceText.ToPlainText).ToList();
        return this.words.All(w => plain.Exists(t => IndexOf(t, w) >= 0));
    }

    public string? Excerpt(string? text, int length = 110)
    {
        var plain = Spaces().Replace(ReferenceText.ToPlainText(text), " ").Trim();
        var first = this.words.Select(w => IndexOf(plain, w)).Where(i => i >= 0).DefaultIfEmpty(-1).Min();
        if (first < 0 || plain.Length <= length)
        {
            return first < 0 ? null : plain;
        }

        var start = first < length / 3 ? 0 : plain.AsSpan(0, first - (length / 4) + 1).LastIndexOf(' ') + 1;
        var end = Math.Min(plain.Length, start + length);
        return $"{(start > 0 ? "…" : string.Empty)}{plain[start..end].TrimEnd()}{(end < plain.Length ? "…" : string.Empty)}";
    }

    private static int IndexOf(string text, string word) => Letters.IndexOf(text, word, Loose);

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
