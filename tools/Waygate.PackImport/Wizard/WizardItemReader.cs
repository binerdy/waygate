using System.Globalization;
using System.Text.RegularExpressions;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;
using Waygate.PackImport.Reading;

namespace Waygate.PackImport.Wizard;

internal static partial class WizardItemReader
{
    public static Item Read(CompendiumEntry entry, MarkdownTable cloaks, UniqueIds ids)
    {
        var row = cloaks.Rows.FirstOrDefault(r => r[0].Equals(entry.Title, StringComparison.OrdinalIgnoreCase));
        var stealth = row is null ? string.Empty : MarkdownTable.Cell(row, cloaks.Column("Stealth")).Trim('-');
        var rarity = entry.Meta["rarity_display"];
        _ = double.TryParse(entry.Meta["weight"], NumberStyles.Float, CultureInfo.InvariantCulture, out var printedWeight);
        return new Item
        {
            Id = ids.For(entry.Title),
            Name = entry.Title,
            Category = row is null ? entry.Meta["category"] : "Cloak",
            Cost = row is null ? Price(entry.Meta["price_display"]) : MarkdownTable.Cell(row, cloaks.Column("Cost")),
            Weight = row is null ? printedWeight : Facts.FirstNumber(MarkdownTable.Cell(row, cloaks.Column("Weight"))),
            Text = string.Join("\n\n", new[] { rarity.Length > 0 ? $"*{rarity}*" : string.Empty, entry.Body, stealth.Length > 0 ? $"**Stealth:** {stealth}" : string.Empty }.Where(t => t.Length > 0)),
            Armor = row is null ? null : ArmorText.Read(MarkdownTable.Cell(row, cloaks.Column("AC"))),
        };
    }

    // One galleon is worth one gold piece; the source prints galleons as "gp".
    private static string Price(string text) => text is "" or "0 gp" ? string.Empty : Gold().Replace(text, " g");

    [GeneratedRegex(@"\s*gp$")]
    private static partial Regex Gold();
}
