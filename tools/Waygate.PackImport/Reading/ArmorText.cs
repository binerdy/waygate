using System.Globalization;
using System.Text.RegularExpressions;
using Waygate.Core.Rules;

namespace Waygate.PackImport.Reading;

internal static partial class ArmorText
{
    public static ArmorProfile? Read(string text)
    {
        var match = Value().Match(text);
        if (!match.Success)
        {
            return null;
        }

        var amount = int.Parse(match.Groups["base"].Value, CultureInfo.InvariantCulture);
        if (match.Groups["shield"].Success)
        {
            return new ArmorProfile(amount, null, true);
        }

        int? cap = match.Groups["cap"].Success ? int.Parse(match.Groups["cap"].Value, CultureInfo.InvariantCulture) : null;
        return new ArmorProfile(amount, match.Groups["dexterity"].Success ? cap : 0);
    }

    [GeneratedRegex(@"^\s*(?<shield>\+)?\s*(?<base>\d+)(?<dexterity>\s*\+\s*(?:your\s+)?Dex\w*(?:[^(]*\(max (?<cap>\d+)\))?)?", RegexOptions.IgnoreCase)]
    private static partial Regex Value();
}
