using System.Globalization;
using System.Text.RegularExpressions;

namespace Waygate.PackImport.Wizard;

internal static partial class FoundryFormula
{
    // Animagus forms print hit points for a proficiency bonus of 3, so their other formulas use it too.
    public const int AnimagusProficiency = 3;

    public static string Resolved(string formula, int modifier, int proficiency)
    {
        var text = formula.Replace("@mod", modifier.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("@prof", proficiency.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("PB", proficiency.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        text = HalfOf().Replace(text, "floor(${number}/2)");
        text = Times().Replace(text, "*");
        string before;
        do
        {
            before = text;
            text = Group().Replace(text, m => Calculated(m.Groups["sum"].Value).ToString(CultureInfo.InvariantCulture));
        }
        while (text != before);

        return Signs().Replace(Spaces().Replace(text, string.Empty), m => m.Value.Count(c => c == '-') % 2 == 1 ? "-" : "+");
    }

    public static string WithProficiency(string text, int proficiency) =>
        Placeholder().Replace(text, m => Resolved($"({m.Groups["formula"].Value})", 0, proficiency));

    private static int Calculated(string sum)
    {
        var total = 0.0;
        foreach (var term in Term().Matches(sum).Select(m => m.Groups))
        {
            var value = double.Parse(term["first"].Value, CultureInfo.InvariantCulture);
            for (var i = 0; i < term["operator"].Captures.Count; i++)
            {
                var factor = double.Parse(term["factor"].Captures[i].Value, CultureInfo.InvariantCulture);
                value = term["operator"].Captures[i].Value == "*" ? value * factor : value / factor;
            }

            total += term["sign"].Value == "-" ? -value : value;
        }

        return (int)Math.Floor(total);
    }

    [GeneratedRegex(@"half\s+(?<number>\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex HalfOf();

    [GeneratedRegex(@"\s*\btimes\b\s*", RegexOptions.IgnoreCase)]
    private static partial Regex Times();

    [GeneratedRegex(@"(?:floor|ceil)?\((?<sum>[\d\s.+\-*/]+)\)")]
    private static partial Regex Group();

    [GeneratedRegex(@"(?<sign>[+-]?)\s*(?<first>\d+(?:\.\d+)?)(?:\s*(?<operator>[*/])\s*(?<factor>\d+(?:\.\d+)?))*")]
    private static partial Regex Term();

    [GeneratedRegex("[+-]{2,}")]
    private static partial Regex Signs();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"\[(?<formula>[^\]]*\bPB\b[^\]]*)\]")]
    private static partial Regex Placeholder();
}
