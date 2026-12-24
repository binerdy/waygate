using System.Globalization;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Rules;

namespace Waygate.Core.Table;

internal static class BaggageChange
{
    public static string Between(Character before, Character after, RulePack pack)
    {
        var had = Count(before);
        var has = Count(after);
        var changes = had.Keys.Union(has.Keys)
            .Select(name => (Name: name, Amount: has.GetValueOrDefault(name) - had.GetValueOrDefault(name)))
            .Append((Name: "gp", Amount: after.Gold - before.Gold))
            .Where(c => c.Amount != 0)
            .Select(c => string.Create(CultureInfo.InvariantCulture, $"{c.Amount:+#;−#} {c.Name}"));
        return string.Join(", ", changes);
        Dictionary<string, int> Count(Character character) => character.Inventory.GroupBy(i => NameOf(i, pack)).ToDictionary(g => g.Key, g => g.Sum(i => i.Quantity));
    }

    public static string NameOf(InventoryItem item, RulePack pack) => item.Name.Length > 0 ? item.Name : pack.FindItem(item.ItemId)?.Name ?? "something";
}
