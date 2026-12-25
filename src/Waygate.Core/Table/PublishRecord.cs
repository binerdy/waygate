namespace Waygate.Core.Table;

public sealed record PublishRecord(string RecordId, bool IsPublished) : Command;
