using Waygate.Core.Dice;

namespace Waygate.Core.Table;

public sealed record RollDice(string Expression, string Label = "", string? CharacterId = null, bool IsSecret = false, RollMode Mode = RollMode.Normal) : Command;
