using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Table;

namespace Waygate.Infrastructure.Ai;

internal sealed class CampaignDirectory
{
    private readonly CampaignState state;
    private readonly Dictionary<string, CampaignNode> nodes;

    public CampaignDirectory(CampaignState state)
    {
        this.state = state;
        this.nodes = state.All<CatalogEntry>()
            .Select(e => new CampaignNode(e.Id, e.Name, e.Alias, e.Kind))
            .Concat(state.All<Character>().Where(c => c.IsActive).Select(c => new CampaignNode(c.Id, c.Name, string.Empty, EntryKind.Hero)))
            .ToDictionary(n => n.Id);
    }

    public IReadOnlyList<CampaignNode> Named(string nameOrId)
    {
        var wanted = ReferenceText.TargetsIn(nameOrId) is [var id] ? id : nameOrId.Trim().TrimStart('@');
        if (this.nodes.TryGetValue(wanted, out var node))
        {
            return [node];
        }

        return wanted.Length == 0 ? [] : [.. this.nodes.Values.Where(n => n.IsCalled(wanted))];
    }

    public IReadOnlyList<CampaignNode> Search(string nameOrId)
    {
        var exact = this.Named(nameOrId);
        var wanted = nameOrId.Trim();
        return exact.Count > 0 || wanted.Length == 0
            ? exact
            : [.. this.nodes.Values.Where(n => n.Name.Contains(wanted, StringComparison.OrdinalIgnoreCase) || n.Alias.Contains(wanted, StringComparison.OrdinalIgnoreCase)).OrderBy(n => n.Name, StringComparer.OrdinalIgnoreCase)];
    }

    public List<Connection> Connections()
    {
        var found = new List<Connection>();
        foreach (var entry in this.state.All<CatalogEntry>())
        {
            found.AddRange(entry.Relations.Select(r => this.Connect(entry.Id, r.TargetId, r.Label)).OfType<Connection>());
            found.AddRange(this.Mentions(entry.Id, entry.Snippets.SelectMany(s => new[] { s.Title, s.Text })));
            if (this.Connect(entry.Id, entry.ParentId, "is part of") is { } parent)
            {
                found.Add(parent);
            }
        }

        foreach (var character in this.state.All<Character>())
        {
            found.AddRange(this.Mentions(character.Id, [character.Backstory]));
        }

        return found;
    }

    public string Link(string? text) =>
        string.Concat(ReferenceText.Split(ReferenceText.FromEditable(text, n => this.Named(n) is [var only] ? only.Id : null)).Select(this.LinkPart));

    private static bool StartsAt(string text, int position, string name) =>
        name.Length > 0
        && string.Compare(text, position, name, 0, name.Length, StringComparison.OrdinalIgnoreCase) == 0
        && (position + name.Length == text.Length || !char.IsLetterOrDigit(text[position + name.Length]));

    private IEnumerable<Connection> Mentions(string sourceId, IEnumerable<string> texts) =>
        texts.SelectMany(ReferenceText.TargetsIn).Distinct().Where(t => t != sourceId).Select(t => this.Connect(sourceId, t, "mentions", true)).OfType<Connection>();

    private Connection? Connect(string sourceId, string? targetId, string label, bool isMention = false) =>
        targetId is not null && this.nodes.TryGetValue(sourceId, out var source) && this.nodes.TryGetValue(targetId, out var target) ? new Connection(source, target, label, isMention) : null;

    private string LinkPart(TextPart part)
    {
        if (part.TargetId is null)
        {
            return this.LinkMentions(part.Text);
        }

        if (this.nodes.ContainsKey(part.TargetId))
        {
            return ReferenceText.Write(part.Text, part.TargetId);
        }

        // Models invent ids; a wrong link is worse than plain text.
        return this.Named(part.Text) is [var known] ? ReferenceText.Write(part.Text, known.Id) : part.Text;
    }

    private string LinkMentions(string text)
    {
        var result = new System.Text.StringBuilder();
        var position = 0;
        while (position < text.Length)
        {
            var isMention = text[position] == '@' && (position == 0 || !char.IsLetterOrDigit(text[position - 1]));
            if (isMention && this.LongestNameAt(text, position + 1) is { } match)
            {
                result.Append(ReferenceText.Write(match.Name, match.Id));
                position += 1 + match.Name.Length;
                continue;
            }

            result.Append(text[position]);
            position++;
        }

        return result.ToString();
    }

    private (string Name, string Id)? LongestNameAt(string text, int position)
    {
        var matches = this.nodes.Values
            .SelectMany(n => new[] { n.Name, n.Alias }.Distinct(StringComparer.OrdinalIgnoreCase).Select(name => (Name: name, n.Id)))
            .Where(m => StartsAt(text, position, m.Name))
            .ToList();
        var longest = matches.Where(m => m.Name.Length == matches.Max(o => o.Name.Length)).ToList();
        return longest is [var only] ? only : null;
    }
}
