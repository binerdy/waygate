namespace Waygate.Infrastructure.Storage;

public sealed record CampaignFile(string Path, string Name, bool IsOwn, string PackId, string Theme, DateTimeOffset ChangedAt);
