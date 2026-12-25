using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Waygate.Core.Localization;

// A sentence with holes: {0} takes any words, {0:0} only a number.
internal sealed partial class SentencePattern
{
    private readonly Regex regex;
    private readonly List<int> order = [];

    public SentencePattern(string sentence, string translation)
    {
        this.Translation = translation;
        var pattern = new StringBuilder("^");
        var at = 0;
        foreach (Match hole in Hole().Matches(sentence))
        {
            var before = sentence[at..hole.Index];

            // Names may end in brackets of their own: "Take the Word (Recharge 5–6) (Wisdom 16)".
            var words = before.EndsWith('(', StringComparison.Ordinal) ? "([^()]+?)" : "(.+?)";
            pattern.Append(Regex.Escape(before)).Append(hole.Groups["number"].Success ? @"(-?[\d.,]+)" : words);
            this.order.Add(int.Parse(hole.Groups["index"].Value, CultureInfo.InvariantCulture));
            this.Weight -= hole.Groups["number"].Success ? 0 : 1;
            at = hole.Index + hole.Length;
        }

        pattern.Append(Regex.Escape(sentence[at..])).Append('$');
        this.Weight += 10 * Hole().Replace(sentence, string.Empty).Length;
        this.regex = new Regex(pattern.ToString(), RegexOptions.CultureInvariant | RegexOptions.Singleline, TimeSpan.FromSeconds(1));
    }

    public string Translation { get; }

    // The more a sentence says itself, the earlier it is tried.
    public int Weight { get; }

    public string[]? Match(string text)
    {
        if (this.regex.Match(text) is not { Success: true } match)
        {
            return null;
        }

        var values = new string[this.order.Count];
        foreach (var (i, index) in this.order.Index())
        {
            values[index] = match.Groups[i + 1].Value;
        }

        return values;
    }

    [GeneratedRegex(@"\{(?<index>\d)(?<number>:0)?\}", RegexOptions.CultureInvariant)]
    private static partial Regex Hole();
}
