namespace Waygate.Infrastructure.Hosting;

public sealed record JoinRequest(string InviteSecret, string MemberId, string MemberSecret, string Name, string DiceSkinId, string? AppVersion = null);
