using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Characters;
using Waygate.Core.Table;

namespace Waygate.Core.Catalog;

public sealed record CampaignGraph(IReadOnlyList<GraphNode> Nodes, IReadOnlyList<GraphEdge> Edges)
{
    public const string ContainsLabel = "contains";
    public const string FightsLabel = "fights";
    public const string NotesLabel = "from the notes";
    public const string WroteLabel = "wrote";

    public static CampaignGraph Build(CampaignState state, string? startId = null, int depth = int.MaxValue, bool withNotes = false)
    {
        ArgumentNullException.ThrowIfNull(state);
        var notes = withNotes ? Linked(state) : [];
        var nodes = state.All<CatalogEntry>().Select(e => new GraphNode(e.Id, e.Name, e.Kind, e.PictureIds.Count > 0 ? e.PictureIds[0] : null, 0))
            .Concat(state.All<Character>().Where(c => c.IsActive).Select(c => new GraphNode(c.Id, c.Name, EntryKind.Hero, c.PortraitId, 0)))
            .Concat(Prepared(state).Select(b => new GraphNode(b.Id, b.Name, EntryKind.Battle, null, 0)))
            .Concat(notes.Select(n => new GraphNode(n.Id, n.Title, EntryKind.Note, null, 0)))
            .ToDictionary(n => n.Id);
        var edges = state.All<CatalogEntry>().SelectMany(EdgesOf)
            .Concat(state.All<Character>().Where(c => c.IsActive).SelectMany(c => Mentions(c.Id, [c.Backstory])))
            .Concat(Prepared(state).SelectMany(EdgesOf))
            .Concat(notes.SelectMany(n => Mentions(n.Id, [n.Text])))
            .Concat(withNotes ? notes.Where(n => n.CharacterId is not null).Select(n => new GraphEdge(n.CharacterId!, n.Id, WroteLabel, true)) : NotedByHeroes(state))
            .Where(e => e.FromId != e.ToId && nodes.ContainsKey(e.FromId) && nodes.ContainsKey(e.ToId))
            .GroupBy(e => (e.FromId, e.ToId))
            .SelectMany(g => g.Any(e => !e.IsMention) ? g.Where(e => !e.IsMention).Distinct() : g.OrderBy(e => e.Label.Length == 0).Take(1))
            .ToList();
        if (startId is null || !nodes.ContainsKey(startId))
        {
            return new CampaignGraph([.. nodes.Values.OrderBy(n => n.Id, StringComparer.Ordinal)], edges);
        }

        var distances = Distances(startId, edges, depth);
        return new CampaignGraph(
            [.. distances.OrderBy(d => d.Value).ThenBy(d => d.Key, StringComparer.Ordinal).Select(d => nodes[d.Key] with { Distance = d.Value })],
            [.. edges.Where(e => distances.ContainsKey(e.FromId) && distances.ContainsKey(e.ToId))]);
    }

    private static IEnumerable<Battle> Prepared(CampaignState state) => state.All<Battle>().Where(b => b.Status == BattleStatus.Prepared);

    // The Dungeon Master sees the heroes themselves tied to what their players wrote about.
    private static IEnumerable<GraphEdge> NotedByHeroes(CampaignState state) =>
        state.All<Note>().Where(n => n.CharacterId is not null).SelectMany(n => Mentions(n.CharacterId!, [n.Title, n.Text])).Select(e => e with { Label = NotesLabel });

    private static List<Note> Linked(CampaignState state)
    {
        var mentioned = state.All<Note>().SelectMany(n => ReferenceText.TargetsIn(n.Text)).ToHashSet();
        return [.. state.All<Note>().Where(n => mentioned.Contains(n.Id) || ReferenceText.TargetsIn(n.Text).Count > 0)];
    }

    private static IEnumerable<GraphEdge> EdgesOf(Battle battle) =>
        battle.Combatants.Select(c => c.EntryId).OfType<string>().Distinct().Select(id => new GraphEdge(battle.Id, id, FightsLabel, false)).Concat(Mentions(battle.Id, [battle.Notes]));

    private static IEnumerable<GraphEdge> EdgesOf(CatalogEntry entry)
    {
        if (entry.ParentId is { } parent)
        {
            yield return new GraphEdge(parent, entry.Id, ContainsLabel, false);
        }

        foreach (var relation in entry.Relations)
        {
            yield return new GraphEdge(entry.Id, relation.TargetId, relation.Label, false);
        }

        foreach (var mention in Mentions(entry.Id, entry.Snippets.Select(s => s.Text)))
        {
            yield return mention;
        }
    }

    private static IEnumerable<GraphEdge> Mentions(string fromId, IEnumerable<string> texts) =>
        texts.SelectMany(ReferenceText.TargetsIn).Distinct().Select(t => new GraphEdge(fromId, t, string.Empty, true));

    private static Dictionary<string, int> Distances(string startId, List<GraphEdge> edges, int depth)
    {
        var neighbours = edges.SelectMany(e => new[] { (e.FromId, e.ToId), (FromId: e.ToId, ToId: e.FromId) }).ToLookup(e => e.FromId, e => e.ToId);
        var found = new Dictionary<string, int> { [startId] = 0 };
        var open = new Queue<string>([startId]);
        while (open.TryDequeue(out var id))
        {
            if (found[id] >= depth)
            {
                continue;
            }

            foreach (var next in neighbours[id].Where(n => !found.ContainsKey(n)))
            {
                found[next] = found[id] + 1;
                open.Enqueue(next);
            }
        }

        return found;
    }
}
