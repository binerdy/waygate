namespace Waygate.Core.Table;

public sealed record OverrideCheck(string CheckId, string CharacterId, bool IsSuccess) : Command;
