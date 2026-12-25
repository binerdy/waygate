namespace Waygate.Core.Table;

public sealed record RegisterMember(string MemberId, string Name, string PublicKey, string DiceSkinId) : Command;
