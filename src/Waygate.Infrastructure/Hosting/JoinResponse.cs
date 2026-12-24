namespace Waygate.Infrastructure.Hosting;

public sealed record JoinResponse(bool IsAccepted, bool IsApproved, string? Error, string CampaignName, string CampaignId, string PackVersion, string? AppVersion = null);
