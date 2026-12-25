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

    public bool Is(string id) => this.ItemId == id || this.Id == id;
}
