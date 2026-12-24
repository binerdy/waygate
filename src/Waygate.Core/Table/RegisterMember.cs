namespace Waygate.Core.Table;

public sealed record RegisterMember(string MemberId, string Name, string SecretHash, string DiceSkinId) : Command;
