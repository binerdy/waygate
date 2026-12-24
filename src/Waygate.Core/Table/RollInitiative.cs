namespace Waygate.Core.Table;

// Without a combatant, everyone the Dungeon Master controls rolls.
public sealed record RollInitiative(string BattleId, string? CombatantId = null, int? PhysicalRoll = null) : Command;
