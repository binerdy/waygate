using Waygate.Core.Dice;

namespace Waygate.Core.Battles;

public sealed record BattleLogLine(string Text, DiceRoll? Roll = null, bool IsSecret = false);
