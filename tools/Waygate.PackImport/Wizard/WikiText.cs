using System.Net;
using System.Text.RegularExpressions;
using Waygate.PackImport.Markup;

namespace Waygate.PackImport.Wizard;

internal static partial class WikiText
{
    public static string Cleaned(string source)
    {
        var text = Fence().Replace(source, string.Empty);
        text = Embed().Replace(text, string.Empty);
        text = Link().Replace(text, m => m.Groups["alias"].Success ? m.Groups["alias"].Value : m.Groups["page"].Value.Split('/')[^1]);
        text = FoundryLinks(text);
        text = Callout().Replace(text, "> **${title}**");
        text = Break().Replace(text, "\n");
        text = Tag().Replace(text, string.Empty);
        text = HomebreweryText.Plain(WebUtility.HtmlDecode(text));
        text = BoldEnd().Replace(text, "**${text}** ");
        text = Rule().Replace(text, string.Empty);
        return MarkdownSection.Joined(MarkdownTables.Normalized(text).Split('\n'));
    }

    public static string FromHtml(string html)
    {
        var text = html.ReplaceLineEndings(" ");
        text = Space().Replace(text, " ");
        text = HtmlHeading().Replace(text, "\n\n**${title}**\n\n");
        text = Item().Replace(text, "\n- ");
        text = Paragraph().Replace(text, "\n\n");
        text = Break().Replace(text, "\n");
        text = CellEnd().Replace(text, " | ");
        text = Strong().Replace(text, "${before}**${text}**${after}");
        text = Tag().Replace(text, string.Empty);
        text = FoundryLinks(HomebreweryText.Plain(WebUtility.HtmlDecode(text)));
        return MarkdownSection.Joined(text.Split('\n').Select(l => l.Trim()));
    }

    private static string FoundryLinks(string text)
    {
        var plain = Compendium().Replace(text, "${label}");
        plain = InlineRoll().Replace(plain, m => m.Groups["label"].Success ? m.Groups["label"].Value : m.Groups["roll"].Value);
        return DiceCode().Replace(plain, "${dice}");
    }

    [GeneratedRegex("^```.*?^```[^\n]*$", RegexOptions.Singleline | RegexOptions.Multiline)]
    private static partial Regex Fence();

    [GeneratedRegex(@"!\[\[[^\]]*\]\]|!\[[^\]]*\]\([^)]*\)")]
    private static partial Regex Embed();

    [GeneratedRegex(@"\[\[(?!/)(?<page>[^\]|#]+)(?:#[^\]|]*)?(?:\\?\|(?<alias>[^\]]+))?\]\]")]
    private static partial Regex Link();

    [GeneratedRegex(@"(?:@(?:Compendium|UUID|Item|Actor|JournalEntry)\[[^\]]*\]|&Reference\[[^\]]*\])\{(?<label>[^}]*)\}|&Reference\[(?<label>\w+)[^\]]*\]")]
    private static partial Regex Compendium();

    [GeneratedRegex(@"\[\[/\w+\s+(?<roll>[^\]]*)\]\](?:\{(?<label>[^}]*)\})?")]
    private static partial Regex InlineRoll();

    [GeneratedRegex(@"`dice:\s*(?<dice>[^`|]+)[^`]*`")]
    private static partial Regex DiceCode();

    [GeneratedRegex(@"^>\s*\[![\w-]+\][+-]?\s*(?<title>\S.*)$", RegexOptions.Multiline)]
    private static partial Regex Callout();

    [GeneratedRegex(@"<br\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex Break();

    [GeneratedRegex("</?[a-z][^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex Tag();

    [GeneratedRegex(@"\*\*(?<text>[^*\s][^*\n]*?[:.]) +\*\* *")]
    private static partial Regex BoldEnd();

    [GeneratedRegex(@"^\s*-{3,}\s*$", RegexOptions.Multiline)]
    private static partial Regex Rule();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();

    [GeneratedRegex("<h[1-6][^>]*>(?<title>.*?)</h[1-6]>", RegexOptions.IgnoreCase)]
    private static partial Regex HtmlHeading();

    [GeneratedRegex("<li[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex Item();

    [GeneratedRegex("</?(?:p|ul|ol|div|section|tr|table)[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex Paragraph();

    [GeneratedRegex("</t[dh]>", RegexOptions.IgnoreCase)]
    private static partial Regex CellEnd();

    [GeneratedRegex(@"<(?:strong|b)>(?<before>\s*)(?<text>[^<\s](?:[^<]*[^<\s])?)(?<after>\s*)</(?:strong|b)>", RegexOptions.IgnoreCase)]
    private static partial Regex Strong();
}
