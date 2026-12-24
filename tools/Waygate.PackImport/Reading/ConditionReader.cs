using System.Text.RegularExpressions;
using Waygate.PackImport.Markup;

namespace Waygate.PackImport.Reading;

internal static partial class ConditionReader
{
    private const string Known = "blinded|charmed|deafened|frightened|grappled|incapacitated|invisible|paralyzed|petrified|poisoned|prone|restrained|stunned|unconscious";

    private static readonly HashSet<string> Ids = [.. Known.Split('|')];

    public static bool IsCondition(string word) => Ids.Contains(word.Lowered());

    // Later sentences usually describe escalations, so only the first inflicting one and a direct addition to it count.
    public static List<string> InflictedFirst(string text)
    {
        var result = new List<string>();
        foreach (var sentence in SentenceEnd().Split(text))
        {
            if (result.Count > 0)
            {
                return Addition().IsMatch(sentence) ? [.. result.Union(Inflicted(sentence))] : result;
            }

            if (Escalation().IsMatch(sentence))
            {
                return result;
            }

            result.AddRange(Inflicted(sentence));
        }

        return result;
    }

    public static IReadOnlyList<string> Inflicted(string text, bool allowsInvisible = false) =>
    [
        .. text.Split(['.', '\n', ';'], StringSplitOptions.RemoveEmptyEntries)
            .Select(s => BesidesPoint().Replace(s, " "))
            .SelectMany(s => Inflicting().Matches(s))
            .SelectMany(m => Condition().Matches(m.Value).Select(c => c.Value.Lowered()))
            .Where(c => allowsInvisible || c != "invisible")
            .Distinct(),
    ];

    [GeneratedRegex(@"\b(?:is|are|be|being|becomes?|become|becoming|and|or|knocked|falls?|fall|falling|drops?|rendered)\s+(?:also\s+|then\s+|magically\s+|instantly\s+|knocked\s+|immediately\s+|both\s+|fully\s+)*(?:" + Known + @")(?:(?:,\s*(?:and\s+|or\s+)?|\s+and\s+|\s+or\s+)(?:is\s+|knocked\s+|falls?\s+|becomes?\s+)?(?:" + Known + @"))*\b", RegexOptions.IgnoreCase)]
    private static partial Regex Inflicting();

    [GeneratedRegex(@"(?<=[.!])\s+|\n+")]
    private static partial Regex SentenceEnd();

    [GeneratedRegex(@"\balso\b|until (?:this|the) grapple ends|^while (?:grappled|poisoned|restrained|charmed|frightened|asleep)|^(?:the (?:\w+ )?(?:target|creature)|it) is\b", RegexOptions.IgnoreCase)]
    private static partial Regex Addition();

    [GeneratedRegex(@"\beach time\b|\bwhenever\b|^as an? (?:bonus )?action|^at the (?:start|end) of|tries to|^at higher", RegexOptions.IgnoreCase)]
    private static partial Regex Escalation();

    [GeneratedRegex(@"\b(" + Known + @")\b", RegexOptions.IgnoreCase)]
    private static partial Regex Condition();

    [GeneratedRegex(@"\b(?:can't|cannot|can not|isn't|aren't|not|never|no longer|won't|immune to|immunity to|against being|advantage on|save against|saves against|ends?|ending|removes?|cures?|if (?:the|a|any|that) (?:target|creature)s? (?:is|was)|if (?:you|it|they) (?:is|are)|(?:creature|target|creatures|targets|enem(?:y|ies)|anyone) (?:that|who|which) (?:is|are)|already|until (?:it|the \w+) is|as if)\b[^,]*", RegexOptions.IgnoreCase)]
    private static partial Regex BesidesPoint();
}
