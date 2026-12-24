namespace Waygate.Core.Table;

public sealed record ClaimCharacter(string CharacterId, string? MemberId = null) : Command;
