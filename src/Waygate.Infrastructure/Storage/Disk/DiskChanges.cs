using Waygate.Core.Campaigns;

namespace Waygate.Infrastructure.Storage.Disk;

public sealed record DiskChanges(IReadOnlyList<Document> Changed, IReadOnlyList<string> Removed)
{
    public bool IsEmpty => this.Changed.Count == 0 && this.Removed.Count == 0;
}
