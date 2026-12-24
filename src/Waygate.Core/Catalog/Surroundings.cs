using Waygate.Core.Battles;
using Waygate.Core.Table;

namespace Waygate.Core.Catalog;

// What can happen when the party is at one node of the graph.
public sealed record Surroundings(IReadOnlyList<Battle> Battles, IReadOnlyList<CatalogEntry> Happenings, IReadOnlyList<CatalogEntry> Others, IReadOnlyList<GameMap> Maps)
{
    private static readonly string[] Playable = [EntryKind.Event, EntryKind.Quest, EntryKind.Secret, EntryKind.Handout];

    public static Surroundings Of(CampaignState state, string id)
    {
        ArgumentNullException.ThrowIfNull(state);
        var maps = state.All<GameMap>().Where(m => m.Id == id || m.Markers.Any(k => k.TargetId == id) || state.Get<Battle>(id)?.MapId == m.Id).ToList();
        var near = CampaignGraph.Build(state, id, 2).Nodes.Where(n => n.Id != id).ToDictionary(n => n.Id, n => n.Distance);
        var entries = state.All<CatalogEntry>().Where(e => near.GetValueOrDefault(e.Id) == 1).OrderBy(e => e.Name, StringComparer.CurrentCulture).ToList();
        var battles = state.All<Battle>()
            .Where(b => b.Status == BattleStatus.Prepared && b.Id != id && (near.ContainsKey(b.Id) || maps.Exists(m => m.Id == b.MapId)))
            .OrderBy(b => near.GetValueOrDefault(b.Id, int.MaxValue))
            .ThenBy(b => b.Name, StringComparer.CurrentCulture);
        return new Surroundings(
            [.. battles],
            [.. entries.Where(e => Playable.Contains(e.Kind)).OrderBy(e => Array.IndexOf(Playable, e.Kind))],
            [.. entries.Where(e => !Playable.Contains(e.Kind))],
            [.. maps.OrderBy(m => m.Name, StringComparer.CurrentCulture)]);
    }
}
