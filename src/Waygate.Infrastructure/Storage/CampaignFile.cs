namespace Waygate.Infrastructure.Storage;

// Problem says why the campaign cannot be opened right now.
public sealed record CampaignFile(string Path, string Name, bool IsOwn, string PackId, string Theme, DateTimeOffset ChangedAt, IReadOnlyList<PlaythroughFile> Playthroughs, string? Problem = null);
