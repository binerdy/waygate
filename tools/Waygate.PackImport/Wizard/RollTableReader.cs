using System.Text.RegularExpressions;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;

namespace Waygate.PackImport.Wizard;

internal static partial class RollTableReader
{
    public static RuleText Read(CompendiumEntry entry, UniqueIds ids)
    {
        var rows = Row().Matches(entry.Meta.Raw).Select(m =>
        {
            var (from, to) = (m.Groups["from"].Value, m.Groups["to"].Value);
            return $"| {(from == to ? from : $"{from}-{to}")} | {Text(m.Groups["text"].Value)} |";
        });
        return new RuleText { Id = ids.For(entry.Title), Name = entry.Title, Category = "Roll tables", Text = $"| {entry.Meta["formula"]} | Result |\n| --- | --- |\n{string.Join('\n', rows)}" };
    }

    private static string Text(string yaml)
    {
        var joined = FrontMatter.Unquoted(Break().Replace(yaml, " "));
        return WikiText.FromHtml(WikiText.Cleaned(joined)).Replace("\n", " ", StringComparison.Ordinal).Replace("|", "/", StringComparison.Ordinal);
    }

    [GeneratedRegex(@"- range:\n\s+- (?<from>\d+)\n\s+- (?<to>\d+)\n(?:(?!\s+- range:)\s+(?!text:)\S.*\n)*?(?<indent>\s+)text: *(?<text>.*(?:\n\k<indent>  .*)*)")]
    private static partial Regex Row();

    [GeneratedRegex(@"\\?\s*\n\s*\\?")]
    private static partial Regex Break();
}
