using System.Text.RegularExpressions;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;

namespace Waygate.PackImport.Reading;

internal static partial class DamageReader
{
    private const string Types = "acid|bludgeoning|blugdeoning|cold|fire|force|lightning|necrotic|piercing|poison|psychic|radiant|slashing|thunder";

    // Reads the first run of linked damage expressions; expressions further on belong to later or conditional effects.
    public static (IReadOnlyList<DamagePart> Parts, int Start, int End, int Total) Read(string text)
    {
        var all = Expression().Matches(text).Where(m => !IsLater(text, m)).ToList();
        var parts = new List<DamagePart>();
        var end = -1;
        foreach (var match in all)
        {
            if (end >= 0 && !Link().IsMatch(text[end..match.Index]))
            {
                break;
            }

            if (Dice(match) != "0")
            {
                parts.Add(new DamagePart(Dice(match), Type(match.Groups["type"].Value)));
            }

            end = match.Index + match.Length;
        }

        return (parts, all.Count > 0 ? all[0].Index : -1, end, Expression().Count(text));
    }

    public static string Compact(string dice) => OneSided().Replace(WhiteSpace().Replace(dice, string.Empty).Replace('–', '-').Replace('D', 'd'), m => m.Groups["sides"].Value == "0" ? "0" : m.Groups["count"].Value);

    private static string Dice(Match match) => Compact(match.Groups["dice"].Success ? match.Groups["dice"].Value : match.Groups["flat"].Value);

    private static string Type(string text) => text.Lowered().Replace("blugdeoning", "bludgeoning", StringComparison.Ordinal);

    private static bool IsLater(string text, Match match)
    {
        var sentence = text[(Math.Max(text.LastIndexOf(". ", match.Index, StringComparison.Ordinal), text.LastIndexOf('\n', match.Index, StringComparison.Ordinal)) + 1)..match.Index];
        return LaterCue().IsMatch(sentence);
    }

    [GeneratedRegex(@"(?:(?<flat>\d+)\s*)?(?:\(?\s*(?<dice>\d+d\d+(?:\s*[+\-–]\s*\d+)?)\s*\)?\s*)(?:(?:magical|nonmagical|points? of|extra|additional)\s+)?(?<type>" + Types + @")\b(?:,?\s+(?:or\s+)?(?:" + Types + @"))*(?:\s+damage)?|(?<flat>\d+)\)?\s+(?<type>" + Types + @")\s+damage|(?<type>" + Types + @")\s+damage\s+equal\s+to\s+(?:\d+\s*)?\(?(?<dice>\d+d\d+(?:\s*[+\-–]\s*\d+)?)", RegexOptions.IgnoreCase)]
    private static partial Regex Expression();

    [GeneratedRegex(@"^(?:\s*\([^)]*\))?\s*,?\s*(?:plus|and|as well as|along with|\+)?(?:\s+(?:an?\s+)?(?:additional|extra))?\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex Link();

    [GeneratedRegex(@"at higher levels|increases? (?:by|to)|start of (?:each|its|their|the)|end of (?:each|its|their)|each time|takes? an? (?:additional|extra)|deals? an? (?:additional|extra)|(?<!advantage )\bif (?!the target is (?:a creature)|it hits|the attack hits)[^,]*,(?:(?!saving throw)[^,])*$|once per|on (?:subsequent|later)|for every|instead", RegexOptions.IgnoreCase)]
    private static partial Regex LaterCue();

    [GeneratedRegex(@"(?<count>\d+)d(?<sides>[01])(?!\d)")]
    private static partial Regex OneSided();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhiteSpace();
}
