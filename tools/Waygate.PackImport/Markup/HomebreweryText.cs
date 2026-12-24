using System.Net;
using System.Text.RegularExpressions;

namespace Waygate.PackImport.Markup;

internal static partial class HomebreweryText
{
    // Marks rows that belong to the group heading above them.
    public const string Indent = "- ";

    public static string Cleaned(string source)
    {
        var text = source.ReplaceLineEndings("\n");
        text = FencedSetup().Replace(text, "\n");
        text = StyleOrComment().Replace(text, string.Empty);
        text = Decoration().Replace(text, string.Empty);
        text = HtmlTable().Replace(text, TableRows);
        text = HtmlHeading().Replace(text, "\n###### ${title}\n");
        text = LineBreak().Replace(text, "\n");
        text = Tag().Replace(text, string.Empty);
        text = Plain(WebUtility.HtmlDecode(text));
        text = Picture().Replace(text, string.Empty);
        text = PageLink().Replace(text, "${label}");
        text = LayoutLine().Replace(text, string.Empty);
        text = MarkdownTables.Normalized(text);
        return BlankLines().Replace(text, "\n\n").Trim();
    }

    public static string Plain(string text) => Invisible().Replace(text, string.Empty)
        .Replace('’', '\'')
        .Replace('‘', '\'')
        .Replace('“', '"')
        .Replace('”', '"')
        .Replace('−', '-')
        .Replace('\u00A0', ' ')
        .Replace('\t', ' ');

    private static string TableRows(Match table)
    {
        var hasLeftTitles = LeftTitle().IsMatch(table.Value);
        var rows = HtmlRow().Matches(UnopenedRow().Replace(table.Value, "</tr><tr><th")).Select(r => $"| {(IndentedRow().IsMatch(r.Groups["cells"].Value) || (hasLeftTitles && CenteredRow().IsMatch(r.Groups["cells"].Value)) ? Indent : string.Empty)}{string.Join(" | ", HtmlCell().Matches(r.Groups["cells"].Value).Select(c => CellText(c.Groups["text"].Value)))} |");
        return $"\n\n{string.Join('\n', rows)}\n\n";
    }

    private static string CellText(string html) => WhiteSpace().Replace(Tag().Replace(html, " "), " ").Replace("|", "/", StringComparison.Ordinal).Trim();

    [GeneratedRegex(@"^```(metadata|css)\n.*?^```\s*$", RegexOptions.Singleline | RegexOptions.Multiline)]
    private static partial Regex FencedSetup();

    [GeneratedRegex("<style.*?</style>|<!--.*?-->", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex StyleOrComment();

    [GeneratedRegex("""<div class=['"](pageNumber|footnote)[^>]*>.*?</div>""", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex Decoration();

    [GeneratedRegex("<table.*?</table>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex HtmlTable();

    [GeneratedRegex("<tr[^>]*>(?<cells>.*?)</tr>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex HtmlRow();

    [GeneratedRegex(@"</tr>\s*<th", RegexOptions.IgnoreCase)]
    private static partial Regex UnopenedRow();

    [GeneratedRegex("""^\s*<td[^>]*text-align:\s*right""", RegexOptions.IgnoreCase)]
    private static partial Regex IndentedRow();

    [GeneratedRegex("""^\s*<td[^>]*text-align:\s*center""", RegexOptions.IgnoreCase)]
    private static partial Regex CenteredRow();

    [GeneratedRegex("""<tr>\s*<th[^>]*text-align:\s*left[^>]*>[^<]*</th>\s*<td""", RegexOptions.IgnoreCase)]
    private static partial Regex LeftTitle();

    [GeneratedRegex("<t[hd][^>]*>(?<text>.*?)</t[hd]>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex HtmlCell();

    [GeneratedRegex(@"<h(?<level>\d)[^>]*>(?<title>.*?)</h\k<level>>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex HtmlHeading();

    [GeneratedRegex(@"<br\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex LineBreak();

    [GeneratedRegex("</?[a-z][^>]*>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex Tag();

    [GeneratedRegex(@"!\[[^\]]*\]\([^)]*\)(\{[^}]*\})?")]
    private static partial Regex Picture();

    [GeneratedRegex(@"\[(?<label>[^\]]*)\]\(#[^)]*\)")]
    private static partial Regex PageLink();

    [GeneratedRegex(@"^(```.*|\\page.*|\\column.*|\{\{.*|\}\}|_{3,}|-{3,}|:+)\s*$", RegexOptions.Multiline)]
    private static partial Regex LayoutLine();

    [GeneratedRegex(@"[\u200B-\u200D\u2060\uFEFF\u00AD]")]
    private static partial Regex Invisible();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhiteSpace();

    [GeneratedRegex(@"[ ]*\n([ ]*\n){2,}")]
    private static partial Regex BlankLines();
}
