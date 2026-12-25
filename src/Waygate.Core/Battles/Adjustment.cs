namespace Waygate.Core.Battles;

public sealed record Adjustment(Combatant Before, Combatant After, bool IsLeftOut = false);
