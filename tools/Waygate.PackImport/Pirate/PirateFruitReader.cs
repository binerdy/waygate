using System.Text.RegularExpressions;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;

namespace Waygate.PackImport.Pirate;

internal static partial class PirateFruitReader
{
    public static IReadOnlyList<RuleText> Read(MarkdownSection book)
    {
        var ids = new UniqueIds();
        return
        [
            .. Sections(book).GroupBy(s => PartNumber().Replace(s.Title, string.Empty).Replace("Example: ", string.Empty, StringComparison.Ordinal)).Select(g => new RuleText
            {
                Id = ids.For(g.Key),
                Name = g.Key,
                Category = Rarity().Match(g.First().Body).Groups["rarity"].Value.Trim(),
                Text = string.Join("\n\n", g.Select(s => MarkdownSection.Joined(Rarity().Replace(s.FullText, string.Empty, 1).Split('\n')))),
            }),
        ];
    }

    public static IEnumerable<MarkdownSection> Sections(MarkdownSection book) => book.Descendants.Where(s => Rarity().IsMatch(s.Body));

    [GeneratedRegex(@"^\*Devil Fruit,\s*(?<rarity>[^*]+)\*\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex Rarity();

    [GeneratedRegex(@"\s+Part \d+$")]
    private static partial Regex PartNumber();
}
