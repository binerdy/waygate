using Waygate.Core.Catalog;

namespace Waygate.Core.Table;

// Free placement ignores speed, walls and reactions; only the Dungeon Master may use it.
public sealed record MoveCombatant(string BattleId, string CombatantId, Cell Destination, bool IsFree = false) : Command;
