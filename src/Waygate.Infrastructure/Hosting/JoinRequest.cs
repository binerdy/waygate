namespace Waygate.Infrastructure.Hosting;

public sealed record JoinRequest(string InviteSecret, string MemberId, string? PublicKey, string? Signature, string Name, string DiceSkinId, string? AppVersion = null, string? OldProof = null);
