using Waygate.Core.Catalog;

namespace Waygate.Core.Campaigns;

public sealed record ChronicleEvent(ChronicleKind Kind, IReadOnlyList<LogEntry> Entries)
{
    public DateTimeOffset At => this.Entries[0].At;

    public LogEntry First => this.Entries[0];

    public bool Mentions(string id) => this.Entries.Any(e => e.EntryId == id || ReferenceText.TargetsIn(e.Text).Contains(id));
}
