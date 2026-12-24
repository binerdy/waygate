namespace Waygate.Core.Table;

public sealed record RollHitPoints(string CharacterId, bool TakesAverage = false) : Command;
