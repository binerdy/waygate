using System.Text.Json.Nodes;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;

namespace Waygate.Infrastructure.Storage.Disk;

// Who knows what and where the heroes stand is part of entries and maps, but differs between playthroughs.
internal sealed class PlaythroughParts(DiskFolder disk, string home, Func<string, string?> nameOf)
{
    private readonly string knownFile = $"{home}/known{DocumentPlace.Extension}";
    private readonly string tokensFile = $"{home}/tokens{DocumentPlace.Extension}";
    private readonly Dictionary<string, List<Unlock>> unlocks = [];
    private readonly Dictionary<string, List<MapMarker>> tokens = [];
    private readonly HashSet<string> wereTokens = [];
    private TrackedFile? known;
    private TrackedFile? placed;

    public static Document WithoutParts(Document document, IReadOnlyDictionary<string, Document> all) => document switch
    {
        CatalogEntry { Unlocks.Count: > 0 } entry => entry with { Unlocks = [] },
        GameMap map when map.Markers.Any(m => IsHero(m, all)) => map with { Markers = [.. map.Markers.Where(m => !IsHero(m, all))] },
        _ => document,
    };

    // The same object comes back when nothing is different.
    public Document Complete(Document document)
    {
        switch (document)
        {
            case CatalogEntry entry:
                var wanted = this.unlocks.GetValueOrDefault(entry.Id) ?? [];
                return entry.Unlocks.Count == wanted.Count && entry.Unlocks.All(wanted.Contains) ? entry : entry with { Unlocks = wanted };
            case GameMap map:
                var here = this.tokens.GetValueOrDefault(map.Id) ?? [];
                var ids = here.Select(m => m.TargetId).ToHashSet();
                var before = map.Markers.Where(m => this.wereTokens.Contains(m.Id) || ids.Contains(m.TargetId)).ToList();
                return before.Count == here.Count && before.All(here.Contains) ? map : map with { Markers = [.. map.Markers.Except(before), .. here] };
            default:
                return document;
        }
    }

    public void Read(NameIndex names, Action<string, UnreadableFileException> report)
    {
        if (this.Changed(this.knownFile, ref this.known, names, report) is { } knowledge)
        {
            this.unlocks.Clear();
            foreach (var (character, entries) in knowledge)
            {
                foreach (var (entry, partIds) in entries as JsonObject ?? [])
                {
                    var target = names.IdOf(entry);
                    this.unlocks[target] = [.. this.unlocks.GetValueOrDefault(target) ?? [], .. (partIds as JsonArray ?? []).Select(p => new Unlock($"{p}", names.IdOf(character)))];
                }
            }
        }

        if (this.Changed(this.tokensFile, ref this.placed, names, report) is { } positions)
        {
            this.wereTokens.UnionWith(this.tokens.Values.SelectMany(t => t).Select(t => t.Id));
            this.tokens.Clear();
            foreach (var (map, markers) in positions)
            {
                this.tokens[names.IdOf(map)] = markers is null ? [] : WaygateYaml.To<List<MapMarker>>(markers, _ => null);
            }
        }
    }

    public void Write(Dictionary<string, Document> all)
    {
        var knowledge = new JsonObject();
        foreach (var (character, entries) in all.Values.OfType<CatalogEntry>()
            .SelectMany(e => e.Unlocks.Select(u => (Entry: e, u.CharacterId, u.PartId)))
            .GroupBy(u => u.CharacterId)
            .Select(g => (g.Key, g.GroupBy(u => u.Entry)))
            .OrderBy(g => nameOf(g.Key), StringComparer.CurrentCulture).ThenBy(g => g.Key, StringComparer.Ordinal))
        {
            knowledge[character] = new JsonObject(entries.OrderBy(e => e.Key.Name, StringComparer.CurrentCulture).ThenBy(e => e.Key.Id, StringComparer.Ordinal).Select(e => KeyValuePair.Create(e.Key.Id, (JsonNode?)new JsonArray([.. e.Select(u => (JsonNode?)u.PartId)]))));
        }

        var positions = new JsonObject();
        foreach (var map in all.Values.OfType<GameMap>().OrderBy(m => m.Name, StringComparer.CurrentCulture).ThenBy(m => m.Id, StringComparer.Ordinal))
        {
            var heroes = map.Markers.Where(m => IsHero(m, all)).ToList();
            this.tokens[map.Id] = heroes;
            if (heroes.Count > 0)
            {
                positions[map.Id] = new JsonArray([.. heroes.Select(WaygateYaml.ToNode)]);
            }
        }

        this.unlocks.Clear();
        foreach (var entry in all.Values.OfType<CatalogEntry>().Where(e => e.Unlocks.Count > 0))
        {
            this.unlocks[entry.Id] = [.. entry.Unlocks];
        }

        var snippets = all.Values.OfType<CatalogEntry>().SelectMany(e => e.Snippets).Where(s => s.Title.Length > 0).DistinctBy(s => s.Id).ToDictionary(s => s.Id, s => s.Title);
        this.Save(this.knownFile, ref this.known, knowledge, id => nameOf(id) ?? snippets.GetValueOrDefault(id));
        this.Save(this.tokensFile, ref this.placed, positions, nameOf);
    }

    public void CopyTo(string folder)
    {
        disk.Copy(this.knownFile, folder + this.knownFile[home.Length..]);
        disk.Copy(this.tokensFile, folder + this.tokensFile[home.Length..]);
    }

    private static bool IsHero(MapMarker marker, IReadOnlyDictionary<string, Document> all) => marker.TargetId is { } id && all.GetValueOrDefault(id) is Character;

    private JsonObject? Changed(string path, ref TrackedFile? tracked, NameIndex names, Action<string, UnreadableFileException> report)
    {
        var stamp = disk.StampOf(path);
        if (stamp == tracked?.Stamp)
        {
            return null;
        }

        if (stamp is null)
        {
            tracked = null;
            return [];
        }

        try
        {
            var root = YamlReader.Read(disk.ReadText(path)).Root;
            names.Resolve(root);
            var fields = root is null ? [] : root as JsonObject ?? throw new UnreadableFileException("The names of the characters are missing.", 1);
            tracked = new TrackedFile(path, fields.ToJsonString(), stamp.Value);
            return fields;
        }
        catch (UnreadableFileException exception)
        {
            report(path, exception);
            return null;
        }
    }

    private void Save(string path, ref TrackedFile? tracked, JsonObject content, Func<string, string?> names)
    {
        var json = content.ToJsonString();
        if (tracked?.Json == json || (tracked is null && content.Count == 0))
        {
            return;
        }

        tracked = new TrackedFile(path, json, disk.WriteText(path, YamlWriter.Write(content, names)));
    }
}
