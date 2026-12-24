using System.Collections.Immutable;
using Waygate.Core.Campaigns;

namespace Waygate.Core.Table;

public sealed record CampaignState(ImmutableDictionary<string, Document> Documents, long Revision = 0)
{
    public static CampaignState Empty { get; } = new([]);

    public CampaignInfo Info => this.Get<CampaignInfo>(CampaignInfo.FixedId) ?? new CampaignInfo();

    public Scene Scene => this.Get<Scene>(Scene.FixedId) ?? new Scene();

    public static CampaignState From(IEnumerable<Document> documents, long revision = 0) =>
        new(documents.ToImmutableDictionary(d => d.Id), revision);

    public T? Get<T>(string? id)
        where T : Document => id is not null && this.Documents.TryGetValue(id, out var found) ? found as T : null;

    public IEnumerable<T> All<T>()
        where T : Document => this.Documents.Values.OfType<T>();
}
