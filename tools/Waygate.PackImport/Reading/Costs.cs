using System.Text.RegularExpressions;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;

namespace Waygate.PackImport.Reading;

internal static partial class Costs
{
    public static ActionCost? InText(string text)
    {
        var match = Use().Match(text);
        if (!match.Success)
        {
            return null;
        }

        return match.Groups["cost"].Value.Lowered() switch
        {
            "reaction" => ActionCost.Reaction,
            "bonus action" => ActionCost.BonusAction,
            _ => ActionCost.Action,
        };
    }

    public static ActionCost Parse(string castingTime)
    {
        if (castingTime.Contains("bonus", StringComparison.OrdinalIgnoreCase))
        {
            return ActionCost.BonusAction;
        }

        return castingTime.Contains("reaction", StringComparison.OrdinalIgnoreCase) ? ActionCost.Reaction : ActionCost.Action;
    }

    [GeneratedRegex(@"\b(?:as an?|as your|use (?:an|a|your)|using (?:an|a|your)|take (?:an|a)|with (?:an|a)|spend (?:an|a)|expend (?:an|a|your)) (?<cost>bonus action|action|reaction)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Use();
}
