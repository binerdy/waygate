using Waygate.Core.Catalog;

namespace Waygate.Core.Table;

// Without a giver it comes from the story, which only the Dungeon Master can hand out.
public sealed record HandOver(string ToId, InventoryItem Item, string? FromId = null) : Command;
