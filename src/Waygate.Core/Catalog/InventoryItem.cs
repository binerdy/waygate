using Waygate.Core.Rules;

namespace Waygate.Core.Catalog;

public sealed record InventoryItem
{
    public string Id { get; init; } = Ids.New();

    public string? ItemId { get; init; }

    public string Name { get; init; } = string.Empty;

    public int Quantity { get; init; } = 1;

    public bool IsEquipped { get; init; }

    public string Notes { get; init; } = string.Empty;

    // What it can do beyond the rules, given to it by the Dungeon Master.
    public IReadOnlyList<ActionDefinition> Powers { get; init; } = [];

    public static InventoryItem Carried(Item item, int quantity = 1)
    {
        ArgumentNullException.ThrowIfNull(item);
        return new InventoryItem { ItemId = item.Id, Name = item.Name, Quantity = quantity, IsEquipped = item.Weapon is not null || item.Armor is not null };
    }

    public bool Is(string id) => this.ItemId == id || this.Id == id;
}
