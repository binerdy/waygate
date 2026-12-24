using System.Text;
using System.Text.RegularExpressions;

namespace Waygate.Infrastructure.Storage.Disk;

internal static partial class FileNames
{
    private const int Longest = 70;

    // The same rules on every system, so a campaign folder can move between them.
    public static string From(string name, string otherwise)
    {
        var clean = new StringBuilder();
        foreach (var letter in name.Trim())
        {
            clean.Append(char.IsControl(letter) || "<>:\"/\\|?*".Contains(letter, StringComparison.Ordinal) ? ' ' : letter);
        }

        var words = string.Join(' ', clean.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (words.Length > Longest)
        {
            words = words[..(char.IsHighSurrogate(words[Longest - 1]) ? Longest - 1 : Longest)];
        }

        words = words.Trim(' ', '.');
        if (words.Length == 0)
        {
            return otherwise;
        }

        return Forbidden().IsMatch(words) ? $"{words}_" : words;
    }

    public static bool IsNumbered(string fileName, string name) => fileName.StartsWith(name, StringComparison.OrdinalIgnoreCase) && Number().IsMatch(fileName[name.Length..]);

    [GeneratedRegex(@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\..*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex Forbidden();

    [GeneratedRegex(@"^( \(\d+\))?$")]
    private static partial Regex Number();
}
