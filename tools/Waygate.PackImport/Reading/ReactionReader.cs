using System.Globalization;
using System.Text.RegularExpressions;

namespace Waygate.PackImport.Reading;

internal static partial class ReactionReader
{
    public static Effect WithDefence(Effect effect, string text)
    {
        var bonus = ArmorBonus().Match(text);
        var halves = !bonus.Success && Halving().IsMatch(text);
        if (!bonus.Success && !halves)
        {
            return effect;
        }

        return effect with
        {
            ArmorClassBonus = bonus.Success ? int.Parse(bonus.Groups["bonus"].Value, CultureInfo.InvariantCulture) : 0,
            HalvesDamage = halves,
            Conditions = [],
            Save = null,
            Damage = [],
        };
    }

    [GeneratedRegex(@"\+?(?<bonus>\d)\s+(?:bonus\s+)?to\s+(?:your|its|their|his|her)?\s*(?:AC|armor class)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ArmorBonus();

    [GeneratedRegex(@"\b(?:halves?|halve) (?:the|that|its) (?:\w+(?:'s)? )?damage|(?:take|takes|taking) (?:only )?half (?:the |of the )?damage|damage (?:is|by) half(?:ved)?", RegexOptions.IgnoreCase)]
    private static partial Regex Halving();
}
