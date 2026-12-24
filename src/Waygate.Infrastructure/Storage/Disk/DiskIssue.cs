namespace Waygate.Infrastructure.Storage.Disk;

public sealed record DiskIssue(string File, int? Line, string Text);
