namespace Waygate.Core.Table;

public sealed record RollDice(string Expression, string Label = "", string? CharacterId = null, bool IsSecret = false) : Command;
