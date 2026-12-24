namespace Waygate.Core.Table;

// A spell or feature used outside a battle, on characters.
public sealed record UseAbility(string CharacterId, string ActionId, IReadOnlyList<string> TargetIds, int SpellLevel = 0) : Command;
