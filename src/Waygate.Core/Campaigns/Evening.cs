namespace Waygate.Core.Campaigns;

public sealed record Evening(DateOnly Day, IReadOnlyList<ChronicleEvent> Events)
{
    public int Count(ChronicleKind kind) => this.Events.Where(e => e.Kind == kind).Sum(e => e.Entries.Count);
}
