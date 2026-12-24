namespace Waygate.Infrastructure.Sessions;

public sealed record PlayerIdentity(string MemberId, string Secret, string Name, string DiceSkinId);
