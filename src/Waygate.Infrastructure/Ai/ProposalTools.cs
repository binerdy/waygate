using System.ComponentModel;
using Microsoft.Extensions.AI;
using Waygate.Core;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Table;
using Waygate.Infrastructure.Sessions;

namespace Waygate.Infrastructure.Ai;

internal sealed class ProposalTools(IGameSession session, TimeProvider timeProvider, Action<string> proposed)
{
    private const int MaxName = 120;
    private const int MaxText = 8000;
    private const int MaxParts = 30;

    public IReadOnlyList<AIFunction> Functions =>
    [
        ToolFactory.Create(this.ProposeEntryAsync, "propose_entry", "Suggests a new entry to the Dungeon Master. Nothing is saved to the campaign until the Dungeon Master accepts it. Write @Name inside texts to link existing entries."),
        ToolFactory.Create(this.ProposeChangesAsync, "propose_changes", "Suggests additional snippets and relations for an existing entry. Nothing changes until the Dungeon Master accepts it. Write @Name inside texts to link existing entries."),
    ];

    private static string Limit(string? text, int length)
    {
        var trimmed = text?.Trim() ?? string.Empty;
        return trimmed.Length <= length ? trimmed : trimmed[..length];
    }

    private static List<Snippet> Snippets(IReadOnlyList<SnippetDraft>? drafts, CampaignDirectory directory) =>
    [
        .. (drafts ?? [])
            .Where(d => !string.IsNullOrWhiteSpace(d.Text))
            .Take(MaxParts)
            .Select(d => new Snippet { Title = Limit(d.Title, MaxName), Text = directory.Link(Limit(d.Text, MaxText)) }),
    ];

    private static List<Relation> Relations(IReadOnlyList<RelationDraft>? drafts, CampaignDirectory directory, List<string> problems)
    {
        var relations = new List<Relation>();
        foreach (var draft in (drafts ?? []).Take(MaxParts))
        {
            if (Find(draft.Target, directory, problems) is { } target)
            {
                relations.Add(new Relation { TargetId = target.Id, Label = Limit(draft.Label, MaxName) });
            }
        }

        return relations;
    }

    private static CampaignNode? Find(string? name, CampaignDirectory directory, List<string> problems)
    {
        var found = directory.Named(name ?? string.Empty);
        if (found is [var only])
        {
            return only;
        }

        problems.Add(found.Count == 0
            ? $"\"{name}\" is not in the campaign yet, so it is not linked."
            : $"\"{name}\" is not unique, so it is not linked. Use an id: {string.Join(", ", found)}");
        return null;
    }

    private async Task<string> ProposeEntryAsync(
        [Description("Person, Location, Faction, Item, Event, Quest, Secret, Creature, Handout, Session or a custom kind.")] string kind,
        [Description("The real name.")] string name,
        [Description("One sentence for the Dungeon Master: why this fits.")] string? reason = null,
        [Description("The name players see until the real one is revealed, for example: the hooded stranger.")] string? alias = null,
        [Description("The description, one paragraph per snippet.")] IReadOnlyList<SnippetDraft>? snippets = null,
        [Description("Connections to existing entries or heroes.")] IReadOnlyList<RelationDraft>? relations = null,
        [Description("Short keywords.")] IReadOnlyList<string>? tags = null,
        [Description("Name or id of the entry this one is part of, for example the town of a tavern.")] string? parent = null,
        CancellationToken cancellationToken = default)
    {
        var title = Limit(name, MaxName);
        var wantedKind = Limit(kind, MaxName);
        if (title.Length == 0 || wantedKind.Length == 0)
        {
            return "Give the entry a kind and a name.";
        }

        if (wantedKind.Equals(EntryKind.Hero, StringComparison.OrdinalIgnoreCase))
        {
            return "Heroes are created by the players. Use the kind Person for other characters.";
        }

        var directory = new CampaignDirectory(session.State);
        if (directory.Named(title).FirstOrDefault(n => n.Kind.Equals(wantedKind, StringComparison.OrdinalIgnoreCase)) is { } known)
        {
            return $"{known} already exists. Use propose_changes to add to it.";
        }

        var problems = new List<string>();
        var entry = new CatalogEntry
        {
            Kind = EntryKind.BuiltIn.FirstOrDefault(k => k.Equals(wantedKind, StringComparison.OrdinalIgnoreCase)) ?? wantedKind,
            Name = title,
            Alias = Limit(alias, MaxName),
            ParentId = string.IsNullOrWhiteSpace(parent) ? null : Find(parent, directory, problems)?.Id,
            Tags = [.. (tags ?? []).Select(t => Limit(t, MaxName)).Where(t => t.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxParts)],
            Snippets = Snippets(snippets, directory),
            Relations = Relations(relations, directory, problems),
        };
        return await this.SaveAsync(entry, [], reason, problems, cancellationToken);
    }

    private async Task<string> ProposeChangesAsync(
        [Description("Id or exact name of the existing entry.")] string id,
        [Description("One sentence for the Dungeon Master: why this fits.")] string? reason = null,
        [Description("Only the new paragraphs; existing ones stay as they are.")] IReadOnlyList<SnippetDraft>? snippets = null,
        [Description("Only the new connections to existing entries or heroes.")] IReadOnlyList<RelationDraft>? relations = null,
        CancellationToken cancellationToken = default)
    {
        var state = session.State;
        var directory = new CampaignDirectory(state);
        var found = directory.Named(id);
        if (found is not [var node] || state.Get<CatalogEntry>(node.Id) is not { } entry)
        {
            return found.Count > 1 ? $"This name is not unique. Use an id: {string.Join(", ", found)}" : $"There is no entry \"{id}\". Use search_catalog, or propose_entry for something new.";
        }

        var problems = new List<string>();
        var newSnippets = Snippets(snippets, directory);
        var newRelations = Relations(relations, directory, problems);
        if (newSnippets.Count + newRelations.Count == 0)
        {
            return string.Join('\n', ["Nothing was proposed: there is no new text and no new relation.", .. problems]);
        }

        return await this.SaveAsync(entry with { Snippets = [.. entry.Snippets, .. newSnippets], Relations = [.. entry.Relations, .. newRelations] }, [.. entry.Snippets.Select(s => s.Id), .. entry.Relations.Select(r => r.Id), .. entry.PictureIds], reason, problems, cancellationToken);
    }

    private async Task<string> SaveAsync(CatalogEntry entry, IReadOnlyList<string> knownPartIds, string? reason, List<string> problems, CancellationToken cancellationToken)
    {
        var proposal = new Proposal { Entry = entry with { Unlocks = [] }, KnownPartIds = knownPartIds, Reason = Limit(reason, MaxText), At = timeProvider.GetUtcNow() };
        var outcome = await session.SendAsync(new PutDocument(proposal, "Proposal by the assistant"), cancellationToken);
        if (outcome.Error is { } error)
        {
            throw new RuleException(error);
        }

        proposed(proposal.Id);
        return string.Join('\n', [$"Proposed \"{entry.Name}\". It waits for the Dungeon Master and is not part of the campaign yet.", .. problems]);
    }
}
