using System.Text.RegularExpressions;

namespace Waygate.App.Toolkit;

internal static partial class Markdown
{
    // Language models write headings and lists even when asked not to; Ui.Rich only knows bold and references.
    public static string Tidy(string text) => Bullet().Replace(Headline().Replace(Noise().Replace(text.Trim(), string.Empty), "**${text}**"), "${indent}• ");

    public static IEnumerable<(string Text, bool IsBold)> Split(string text)
    {
        var position = 0;
        foreach (var match in Bold().Matches(text).Cast<Match>())
        {
            yield return (text[position..match.Index], false);
            yield return (match.Groups["text"].Value, true);
            position = match.Index + match.Length;
        }

        yield return (text[position..], false);
    }

    [GeneratedRegex(@"\*\*(?<text>[^*\n]+)\*\*")]
    private static partial Regex Bold();

    [GeneratedRegex(@"^>[ \t]?|(?<=\S[ \t])[ \t]+", RegexOptions.Multiline)]
    private static partial Regex Noise();

    [GeneratedRegex(@"^#{1,6}[ \t]+\**(?<text>[^*\r\n]+)\**[ \t]*$", RegexOptions.Multiline)]
    private static partial Regex Headline();

    [GeneratedRegex(@"^(?<indent>[ \t]*)[-*][ \t]+", RegexOptions.Multiline)]
    private static partial Regex Bullet();
}
