namespace Waygate.Infrastructure.Storage.Disk;

// What one file contained when Waygate last read or wrote it.
internal sealed record TrackedFile(string Path, string Json, FileStamp Stamp);
