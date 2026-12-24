namespace Waygate.Core.Table;

// Works on a copy, so the prepared battle can be used again.
public sealed record StartBattle(string BattleId, bool AddsHeroes = true) : Command;
