namespace Waygate.Infrastructure.Storage.Disk;

internal readonly record struct FileStamp(DateTime ChangedAt, long Length);
