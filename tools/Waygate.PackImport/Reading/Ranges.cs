using System.Globalization;
using System.Text.RegularExpressions;

namespace Waygate.PackImport.Reading;

internal static partial class Ranges
{
    private const int FeetPerMile = 5280;

    // Sight and unlimited ranges need a number; no battle map is larger.
    private const int BeyondTheMap = 10_000;

    public static int Feet(string range)
    {
        var match = Distance().Match(range);
        if (match.Success)
        {
            var amount = double.Parse(match.Groups["amount"].Value.Replace(",", string.Empty, StringComparison.Ordinal), CultureInfo.InvariantCulture);
            return match.Groups["unit"].Value.StartsWith("mi", StringComparison.OrdinalIgnoreCase) ? Math.Max(5, (int)(amount * FeetPerMile)) : (int)amount;
        }

        return range.Contains("sight", StringComparison.OrdinalIgnoreCase) || range.Contains("unlimited", StringComparison.OrdinalIgnoreCase) || range.Contains("special", StringComparison.OrdinalIgnoreCase) ? BeyondTheMap : 5;
    }

    public static bool IsSelf(string range) => range.StartsWith("self", StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"(?<amount>\d[\d,]*(?:\.\d+)?)[\s-]*(?<unit>ft|feet|foot|mi)", RegexOptions.IgnoreCase)]
    private static partial Regex Distance();
}
