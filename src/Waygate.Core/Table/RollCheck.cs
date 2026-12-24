namespace Waygate.Core.Table;

public sealed record RollCheck(string CheckId, string CharacterId, int? PhysicalRoll = null) : Command;
