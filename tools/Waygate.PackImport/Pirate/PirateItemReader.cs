using System.Globalization;
using System.Text.RegularExpressions;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;
using Waygate.PackImport.Reading;

namespace Waygate.PackImport.Pirate;

internal static partial class PirateItemReader
{
    public static IReadOnlyList<Item> Read(MarkdownSection equipment, MarkdownSection treasure)
    {
        var ids = new UniqueIds();
        var descriptions = equipment.Descendants.SelectMany(s => NamedParagraphs.Read(s.Lines.Where(l => !l.StartsWith('|', StringComparison.Ordinal)), out _)).ToList();
        var items = new List<Item>();
        foreach (var (section, table) in equipment.Children.SelectMany(s => MarkdownTables.Read(s.AllLines).Select(t => (s, t))))
        {
            items.AddRange(FromTable(section, table, descriptions));
        }

        items.AddRange(descriptions.Select(Pack).OfType<Item>());
        items.AddRange(descriptions.Where(d => SpecialKind(d.Name) is not null).Select(d => new Item { Id = string.Empty, Name = d.Name, Category = SpecialKind(d.Name)!, Text = d.Text }));
        items.AddRange(treasure.Require("Special Magic Items A-Z").Children.Select(s => new Item { Id = string.Empty, Name = s.Title, Category = "Magic item", Text = s.FullText }));
        return [.. items.DistinctBy(i => (i.Name, i.Category)).Select(i => i with { Id = ids.For(i.Name) })];
    }

    private static IEnumerable<Item> FromTable(MarkdownSection section, MarkdownTable table, IReadOnlyList<(string Name, string Text)> descriptions)
    {
        var (costs, isWeapons, isArmor) = (table.Column("Cost"), table.Column("Properties") >= 0, table.Column("Armor") == 0);
        var isGear = table.Column("Item") == 0 && table.Column("Rarity") < 0;
        if (costs < 0 || !(isWeapons || isArmor || isGear))
        {
            yield break;
        }

        var fallback = Fallback(section, table);
        var group = string.Empty;
        foreach (var row in table.Rows)
        {
            var isIndented = row[0].StartsWith(HomebreweryText.Indent, StringComparison.Ordinal);
            var name = row[0].Replace("*", string.Empty, StringComparison.Ordinal).TrimStart('-', ' ');
            if (row.Skip(1).All(c => c.Length == 0))
            {
                group = name;
                continue;
            }

            group = isIndented || isWeapons || isArmor ? group : string.Empty;
            var isSaddle = group == "Saddle";
            var isExpense = fallback == "Expenses" && group.Length > 0;
            var item = new Item
            {
                Id = string.Empty,
                Name = isSaddle || isExpense ? $"{group}, {name.Lowered()}" : Names.Capitalized(name),
                Category = group.Length > 0 && !isSaddle && !isExpense ? Names.Capitalized(group) : fallback,
                Cost = MarkdownTable.Cell(row, costs).Trim('-'),
                Weight = Weight(MarkdownTable.Cell(row, table.Column("Weight"))),
                Weapon = isWeapons ? Weapon(MarkdownTable.Cell(row, table.Column("Damage")), MarkdownTable.Cell(row, table.Column("Properties")), group) : null,
                Armor = isArmor ? ArmorText.Read(MarkdownTable.Cell(row, table.Column("Armor Class (AC)"))) : null,
            };
            yield return item with { Text = Description(item, table, row, descriptions, group) };
        }
    }

    private static string Description(Item item, MarkdownTable table, IReadOnlyList<string> row, IReadOnlyList<(string Name, string Text)> descriptions, string group)
    {
        var key = Key(item.Name);
        var text = descriptions.FirstOrDefault(d => Key(d.Name) == key).Text
            ?? descriptions.FirstOrDefault(d => Key(d.Name).Length > 2 && (key.StartsWith(Key(d.Name), StringComparison.Ordinal) || key.EndsWith(Key(d.Name), StringComparison.Ordinal))).Text
            ?? (group.Length > 0 ? descriptions.FirstOrDefault(d => Key(d.Name) == Key(group)).Text : null)
            ?? string.Empty;
        var facts = table.Headers.Select((h, i) => (Header: h, Value: MarkdownTable.Cell(row, i)))
            .Where(f => f.Header is not ("Item" or "Name" or "Armor" or "Cost" or "Weight" or "Damage" or "Armor Class (AC)") && f.Value is not ("" or "-"))
            .Select(f => $"**{f.Header}:** {f.Value}");
        var full = string.Join("\n\n", new[] { text, string.Join(" · ", facts) }.Where(t => t.Length > 0));
        return full.Length > 0 || item.Weapon is not null || item.Armor is not null ? full : $"{item.Category}.";
    }

    private static WeaponProfile Weapon(string damage, string properties, string group)
    {
        var match = DamageCell().Match(damage);
        var range = RangeText().Match(properties);
        var isRanged = group.Contains("Ranged", StringComparison.OrdinalIgnoreCase);
        return new WeaponProfile
        {
            Damage = match.Success ? match.Groups["dice"].Value : "0",
            DamageType = match.Success ? match.Groups["type"].Value.Lowered().Replace("blugdeoning", "bludgeoning", StringComparison.Ordinal) : "bludgeoning",
            IsFinesse = properties.Contains("finesse", StringComparison.OrdinalIgnoreCase),
            IsRanged = isRanged,
            ReachFeet = ReachProperty().IsMatch(properties) ? 10 : 5,
            RangeFeet = range.Success ? Facts.FirstNumber(range.Groups["near"].Value) : 0,
            LongRangeFeet = range.Success ? Facts.FirstNumber(range.Groups["far"].Value) : 0,
        };
    }

    private static Item? Pack((string Name, string Text) paragraph)
    {
        var match = PackTitle().Match(paragraph.Name);
        return match.Success ? new Item { Id = string.Empty, Name = match.Groups["name"].Value, Category = "Equipment pack", Cost = match.Groups["cost"].Value, Text = paragraph.Text } : null;
    }

    private static string? SpecialKind(string name)
    {
        if (name.EndsWith("Star", StringComparison.Ordinal))
        {
            return "Star";
        }

        if (name.EndsWith("Dial", StringComparison.Ordinal) || name.EndsWith("Dial (Rare)", StringComparison.Ordinal))
        {
            return "Dial";
        }

        return name.EndsWith("Den Den Mushi", StringComparison.Ordinal) ? "Den Den Mushi" : null;
    }

    private static string Fallback(MarkdownSection section, MarkdownTable table)
    {
        if (table.Column("Carrying Capacity") >= 0)
        {
            return "Mount";
        }

        if (table.Column("Crew Max") >= 0)
        {
            return "Waterborne vehicle";
        }

        if (section.Title.StartsWith("Mounts", StringComparison.OrdinalIgnoreCase))
        {
            return "Tack and vehicles";
        }

        return table.Rows.Any(r => r[0].Contains("Artisan", StringComparison.OrdinalIgnoreCase)) ? "Tool" : section.Title.Replace(" and Shields", string.Empty, StringComparison.Ordinal);
    }

    private static double Weight(string text)
    {
        var match = Pounds().Match(text);
        if (!match.Success)
        {
            return 0;
        }

        var whole = match.Groups["whole"].Success ? double.Parse(match.Groups["whole"].Value.Replace(",", string.Empty, StringComparison.Ordinal), CultureInfo.InvariantCulture) : 0;
        return match.Groups["part"].Success ? whole + (double.Parse(match.Groups["part"].Value, CultureInfo.InvariantCulture) / double.Parse(match.Groups["of"].Value, CultureInfo.InvariantCulture)) : whole;
    }

    private static string Key(string name) => string.Concat(FeatureLevels.Key(name).TakeWhile(c => c != '('));

    [GeneratedRegex(@"^(?<dice>\d+d\d+|\d+)\s+(?<type>\w+)")]
    private static partial Regex DamageCell();

    [GeneratedRegex(@"range (?<near>\d+)/(?<far>\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex RangeText();

    [GeneratedRegex(@"\breach\b", RegexOptions.IgnoreCase)]
    private static partial Regex ReachProperty();

    [GeneratedRegex(@"^(?<name>[\w' ]+Pack)\s*\((?<cost>฿[\d,]+)\)")]
    private static partial Regex PackTitle();

    [GeneratedRegex(@"^\s*(?:(?<whole>[\d,]+)(?!/)(?:\s+(?<part>\d+)/(?<of>\d+))?|(?<part>\d+)/(?<of>\d+))")]
    private static partial Regex Pounds();
}
