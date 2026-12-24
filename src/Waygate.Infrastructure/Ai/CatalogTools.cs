using System.ComponentModel;
using Microsoft.Extensions.AI;
using Waygate.Core;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Table;
using Waygate.Infrastructure.Sessions;

namespace Waygate.Infrastructure.Ai;

internal sealed class CatalogTools(IGameSession session)
{
    private const int MaxHits = 20;
    private const int MaxConnections = 100;
    private const int MaxDepth = 3;
    private const int ExtractLength = 200;

    public IReadOnlyList<AIFunction> Functions =>
    [
        ToolFactory.Create(this.Search, "search_catalog", "Finds entries of the campaign (persons, places, factions, items, events, quests, secrets, creatures) and heroes by words in names, tags and texts."),
        ToolFactory.Create(this.Read, "read_entry", "Returns everything known about one entry or hero: all snippets, connections in both directions and mentions in both directions."),
        ToolFactory.Create(this.ListConnections, "list_connections", "Lists how an entry or hero is connected to others, including connections of connections."),
    ];

    private static string TextOf(CatalogEntry entry) =>
        ReferenceText.ToPlainText(string.Join(' ', [entry.Alias, .. entry.Tags, .. entry.Snippets.SelectMany(s => new[] { s.Title, s.Text }), .. entry.Inventory.Select(i => i.Name)]));

    private static string Choices(IReadOnlyList<CampaignNode> found) =>
        string.Join('\n', ["Several entries fit. Use the id of one of them:", .. found.Take(MaxHits).Select(n => $"- {n}")]);

    private static string Describe(Connection connection) =>
        connection.IsMention ? $"- {connection.Source} mentions {connection.Target}" : $"- {connection.Source} -> {connection.Label} -> {connection.Target}";

    private string Search(
        [Description("Words to look for. Leave empty to list everything.")] string? query = null,
        [Description("Only this kind: Person, Location, Faction, Item, Event, Quest, Secret, Creature, Handout, Session, Hero or a custom kind.")] string? kind = null)
    {
        var state = session.State;
        var words = TextSearch.Words(query);
        var entries = state.All<CatalogEntry>().Select(e => (Node: new CampaignNode(e.Id, e.Name, e.Alias, e.Kind), Text: TextOf(e)));
        var heroes = state.All<Character>().Where(c => c.IsActive).Select(c => (Node: new CampaignNode(c.Id, c.Name, string.Empty, EntryKind.Hero), Text: ReferenceText.ToPlainText(c.Backstory)));
        var hits = entries.Concat(heroes)
            .Where(h => string.IsNullOrWhiteSpace(kind) || h.Node.Kind.Equals(kind.Trim(), StringComparison.OrdinalIgnoreCase))
            .Select(h => (h.Node, h.Text, Score: TextSearch.Score(words, h.Node.Name, h.Text)))
            .Where(h => h.Score > 0)
            .OrderByDescending(h => h.Score)
            .ThenBy(h => h.Node.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (hits.Count == 0)
        {
            return "Nothing found. Try other words or leave the kind out.";
        }

        var heading = hits.Count > MaxHits ? $"{hits.Count} found, the best {MaxHits}:" : $"{hits.Count} found:";
        return string.Join('\n', [heading, .. hits.Take(MaxHits).Select(h => $"- {h.Node}: {TextSearch.Extract(h.Text, words, ExtractLength)}")]);
    }

    private string Read([Description("Id or name of the entry or hero.")] string entry)
    {
        var state = session.State;
        var directory = new CampaignDirectory(state);
        var found = directory.Search(entry);
        if (found is not [var node])
        {
            return found.Count == 0 ? $"There is no entry called \"{entry}\". Use search_catalog." : Choices(found);
        }

        var connections = directory.Connections();
        return string.Join('\n', [
            .. state.Get<Character>(node.Id) is { } hero ? HeroText.Describe(hero, session) : this.Describe(state, state.Get<CatalogEntry>(node.Id)!),
            .. Section("Connections", connections.Where(c => !c.IsMention && (c.Source.Id == node.Id || c.Target.Id == node.Id))),
            .. Section("Mentions", connections.Where(c => c.IsMention && c.Source.Id == node.Id)),
            .. Section("Mentioned by", connections.Where(c => c.IsMention && c.Target.Id == node.Id)),
        ]);

        static IEnumerable<string> Section(string title, IEnumerable<Connection> lines)
        {
            var list = lines.Select(Describe).ToList();
            return list.Count == 0 ? [] : [$"{title}:", .. list];
        }
    }

    private IEnumerable<string> Describe(CampaignState state, CatalogEntry entry)
    {
        yield return $"{entry.Name} (id: {entry.Id}, {entry.Kind})";
        if (entry.Alias.Length > 0)
        {
            yield return $"Known to players as: {entry.Alias}";
        }

        if (entry.Tags.Count > 0)
        {
            yield return $"Tags: {string.Join(", ", entry.Tags)}";
        }

        if (entry.Stats is { } stats)
        {
            yield return $"Game values: {RuleTools.Values(stats)}";
        }

        if (entry.Inventory.Count > 0)
        {
            yield return $"Carries: {HeroText.Inventory(entry.Inventory)}";
        }

        foreach (var snippet in entry.Snippets)
        {
            yield return $"[{(snippet.Title.Length > 0 ? snippet.Title : "Untitled")}]{this.Audience(state, entry, snippet.Id)} {snippet.Text}";
        }
    }

    private string Audience(CampaignState state, CatalogEntry entry, string snippetId)
    {
        if (!session.IsDungeonMaster)
        {
            return string.Empty;
        }

        var names = entry.Unlocks.Where(u => u.PartId == snippetId).Select(u => state.Get<Character>(u.CharacterId)?.Name).OfType<string>().ToList();
        return names.Count == 0 ? " (hidden from all players)" : $" (known to {string.Join(", ", names)})";
    }

    private string ListConnections(
        [Description("Id or name of the entry or hero to start from.")] string entry,
        [Description("How many steps to follow, 1 to 3.")] int depth = 1)
    {
        var directory = new CampaignDirectory(session.State);
        var found = directory.Search(entry);
        if (found is not [var start])
        {
            return found.Count == 0 ? $"There is no entry called \"{entry}\". Use search_catalog." : Choices(found);
        }

        var all = directory.Connections();
        var reached = new HashSet<string> { start.Id };
        var lines = new List<Connection>();
        for (var step = 0; step < Math.Clamp(depth, 1, MaxDepth); step++)
        {
            var next = all.Where(c => reached.Contains(c.Source.Id) || reached.Contains(c.Target.Id)).Except(lines).ToList();
            lines.AddRange(next);
            reached.UnionWith(next.SelectMany(c => new[] { c.Source.Id, c.Target.Id }));
        }

        if (lines.Count == 0)
        {
            return $"{start} has no connections.";
        }

        var heading = lines.Count > MaxConnections ? $"{lines.Count} connections around {start}, the nearest {MaxConnections}:" : $"{Quantity.Of(lines.Count, "connection")} around {start}:";
        return string.Join('\n', [heading, .. lines.Take(MaxConnections).Select(Describe)]);
    }
}
