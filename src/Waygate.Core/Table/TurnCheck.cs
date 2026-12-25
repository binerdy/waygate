namespace Waygate.Core.Table;

// Uses something after the roll of a check, or lets the roll stand.
public sealed record TurnCheck(string CheckId, string CharacterId, string? ActionId) : Command;
