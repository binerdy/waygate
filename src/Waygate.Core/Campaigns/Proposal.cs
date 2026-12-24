using Waygate.Core.Catalog;

namespace Waygate.Core.Campaigns;

public sealed record Proposal : Document
{
    public string Reason { get; init; } = string.Empty;

    public required CatalogEntry Entry { get; init; }

    public DateTimeOffset At { get; init; }

    // What the entry already had when the suggestion was made: missing later means the Dungeon Master deleted it.
    public IReadOnlyList<string> KnownPartIds { get; init; } = [];

    // Whatever was written since the suggestion was made stays; only new parts are added.
    public CatalogEntry ApplyTo(CatalogEntry? known) => known is null ? this.Entry : this.Merge(known);

    private bool IsNew(string partId, IEnumerable<string> knownIds) => !this.KnownPartIds.Contains(partId) && !knownIds.Contains(partId);

    private CatalogEntry Merge(CatalogEntry known) => known with
    {
        Tags = [.. known.Tags.Union(this.Entry.Tags)],
        Snippets = [.. known.Snippets, .. this.Entry.Snippets.Where(s => this.IsNew(s.Id, known.Snippets.Select(k => k.Id)))],
        Relations = [.. known.Relations, .. this.Entry.Relations.Where(r => this.IsNew(r.Id, known.Relations.Select(k => k.Id)))],
        PictureIds = [.. known.PictureIds.Union(this.Entry.PictureIds.Except(this.KnownPartIds))],
        Stats = known.Stats ?? this.Entry.Stats,
    };
}
