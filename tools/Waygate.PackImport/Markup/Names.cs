using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Waygate.PackImport.Markup;

internal static partial class Names
{
    private static readonly string[] SmallNumbers = ["zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve"];

    public static string Slug(string name)
    {
        var plain = new StringBuilder();
        foreach (var letter in name.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && c is not ('\'' or '’')))
        {
            plain.Append(char.IsAsciiLetterOrDigit(letter) ? char.ToLowerInvariant(letter) : '-');
        }

        return Dashes().Replace(plain.ToString(), "-").Trim('-');
    }

    public static string Lowered(this string text) => string.Concat(text.Select(char.ToLowerInvariant));

    public static int? Number(string word)
    {
        if (int.TryParse(word.Replace(",", string.Empty, StringComparison.Ordinal), CultureInfo.InvariantCulture, out var number))
        {
            return number;
        }

        var index = Array.IndexOf(SmallNumbers, word.Lowered());
        return index >= 0 ? index : null;
    }

    public static string Capitalized(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    [GeneratedRegex("-{2,}")]
    private static partial Regex Dashes();
}
