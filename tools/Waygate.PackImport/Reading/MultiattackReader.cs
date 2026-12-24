using System.Text.RegularExpressions;
using Waygate.PackImport.Markup;

namespace Waygate.PackImport.Reading;

internal static partial class MultiattackReader
{
    public static int Count(string text)
    {
        var total = Total().Match(text);
        if (total.Success)
        {
            return Math.Max(1, Names.Number(total.Groups["count"].Value) ?? 1);
        }

        var sentence = Alternative().Split(text.Split(". ")[0])[0];
        return Math.Clamp(Each().Matches(sentence).Sum(m => Names.Number(m.Groups["count"].Value) ?? 0), 1, 12);
    }

    [GeneratedRegex(@"\b(?:makes?|attacks?)\s+(?:up to\s+)?(?<count>two|three|four|five|six|seven|eight|\d+)\s+(?:(?!and\b|with\b)[\w'-]+\s+){0,4}?(?:attacks?|times)\b(?!\s+and\s+(?:one|two|three))", RegexOptions.IgnoreCase)]
    private static partial Regex Total();

    [GeneratedRegex(@"\s+or\s+(?=(?:one|two|three|four|five|six)\b)", RegexOptions.IgnoreCase)]
    private static partial Regex Alternative();

    [GeneratedRegex(@"\b(?<count>one|two|three|four|five|six)\b(?! of (?:the|them|these|which))(?!-)", RegexOptions.IgnoreCase)]
    private static partial Regex Each();
}
