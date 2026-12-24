using System.Text.RegularExpressions;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;

namespace Waygate.PackImport.Reading;

internal static partial class Abilities
{
    public const string Pattern = "strength|dexterity|constitution|intelligence|wisdom|charisma|consitution";

    public static Ability? Parse(string? text) => text?.Trim().Lowered() switch
    {
        "strength" or "str" => Ability.Strength,
        "dexterity" or "dex" => Ability.Dexterity,
        "constitution" or "con" or "consitution" => Ability.Constitution,
        "intelligence" or "int" => Ability.Intelligence,
        "wisdom" or "wis" => Ability.Wisdom,
        "charisma" or "cha" => Ability.Charisma,
        _ => null,
    };

    public static IReadOnlyList<Ability> In(string text) => [.. Word().Matches(text).Select(m => Parse(m.Value)!.Value).Distinct()];

    [GeneratedRegex(@"\b(" + Pattern + @")\b", RegexOptions.IgnoreCase)]
    private static partial Regex Word();
}
