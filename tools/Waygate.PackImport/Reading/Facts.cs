using System.Globalization;
using System.Text.RegularExpressions;
using Waygate.Core.Battles;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;

namespace Waygate.PackImport.Reading;

internal static partial class Facts
{
    private static readonly string[] Sizes = ["Tiny", "Small", "Medium", "Large", "Huge", "Gargantuan"];

    private static readonly HashSet<int> StandardExperience = [.. new[] { 0, 0.125, 0.25, 0.5 }.Concat(Enumerable.Range(1, 30).Select(c => (double)c)).Select(ChallengeTable.ExperienceFor)];

    public static int FirstNumber(string text, int fallback = 0)
    {
        var match = Number().Match(text);
        return match.Success ? int.Parse(match.Value.Replace(",", string.Empty, StringComparison.Ordinal), CultureInfo.InvariantCulture) : fallback;
    }

    public static string? Dice(string text)
    {
        var match = DiceText().Match(text);
        return match.Success ? DamageReader.Compact(match.Value) : null;
    }

    public static double Challenge(string text)
    {
        var match = Fraction().Match(text);
        return match.Success ? 1.0 / int.Parse(match.Groups["part"].Value, CultureInfo.InvariantCulture) : FirstNumber(text);
    }

    // Sources print 0, 10 or a slightly different number for many creatures; custom values near the standard are kept.
    public static int Experience(double challenge, int printed)
    {
        var standard = ChallengeTable.ExperienceFor(challenge);
        return printed >= standard / 2 && printed <= standard * 2 && printed > 0 && !StandardExperience.Contains(printed) ? printed : standard;
    }

    public static string Size(string text) => Sizes.FirstOrDefault(s => text.Contains(s, StringComparison.OrdinalIgnoreCase)) ?? "Medium";

    public static IReadOnlyList<string> List(string text) =>
    [
        .. (text.Contains(';', StringComparison.Ordinal) ? text.Split(';').SelectMany(p => p.Contains("nonmagical", StringComparison.OrdinalIgnoreCase) ? [p] : p.Split(',')) : Whole(text))
            .Select(p => LeadingAnd().Replace(p, string.Empty).Trim(' ', '.', '-').Lowered())
            .Where(p => p.Length > 0),
    ];

    public static IReadOnlyList<string> Conditions(string text) =>
        [.. List(Aside().Replace(text, string.Empty)).Select(c => c.Replace("fightened", "frightened", StringComparison.Ordinal))];

    public static Dictionary<Ability, int> Saves(string text) => SaveBonus().Matches(text)
        .GroupBy(m => Abilities.Parse(m.Groups["ability"].Value[..3])!.Value)
        .ToDictionary(g => g.Key, g => int.Parse(g.First().Groups["bonus"].Value.Replace(" ", string.Empty, StringComparison.Ordinal), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture));

    public static AbilityScores Scores(IReadOnlyList<int> scores) => scores.Count < 6 ? new AbilityScores() : new AbilityScores(scores[0], scores[1], scores[2], scores[3], scores[4], scores[5]);

    private static string[] Whole(string text) => text.Contains("nonmagical", StringComparison.OrdinalIgnoreCase) ? [text] : text.Split(',');

    [GeneratedRegex(@"\s*\([^)]*\)")]
    private static partial Regex Aside();

    [GeneratedRegex(@"\d[\d,]*")]
    private static partial Regex Number();

    [GeneratedRegex(@"\d+d\d+(\s*[+\-–]\s*\d+)?", RegexOptions.IgnoreCase)]
    private static partial Regex DiceText();

    [GeneratedRegex(@"^\s*1/(?<part>\d)")]
    private static partial Regex Fraction();

    [GeneratedRegex(@"^\s*and\s+", RegexOptions.IgnoreCase)]
    private static partial Regex LeadingAnd();

    [GeneratedRegex(@"\b(?<ability>str|dex|con|int|wis|cha)\w*\s*(?<bonus>[+\-]\s*\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex SaveBonus();
}
