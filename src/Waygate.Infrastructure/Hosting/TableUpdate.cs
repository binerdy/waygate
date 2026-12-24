using Waygate.Core.Campaigns;
using Waygate.Core.Table;

namespace Waygate.Infrastructure.Hosting;

public sealed record TableUpdate
{
    public long Revision { get; init; }

    // A full update replaces everything the player had before.
    public bool IsComplete { get; init; }

    public IReadOnlyList<Document> Changed { get; init; } = [];

    public IReadOnlyList<string> Removed { get; init; } = [];

    public IReadOnlyList<TableSignal> Signals { get; init; } = [];
}
