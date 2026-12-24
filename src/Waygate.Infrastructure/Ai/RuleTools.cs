using System.ComponentModel;
using System.Globalization;
using Microsoft.Extensions.AI;
using Waygate.Core;
using Waygate.Core.Rules;
using Waygate.Infrastructure.Sessions;

namespace Waygate.Infrastructure.Ai;

internal sealed class RuleTools(IGameSession session)
{
    private const int MaxHits = 8;
    private const int ExtractLength = 800;

    public IReadOnlyList<AIFunction> Functions =>
    [
        ToolFactory.Create(this.Search, "search_rules", "Searches the rule book of this campaign: spells, creatures, items, class and species features, feats, powers, conditions and chapters. Returns short extracts."),
    ];

    public static string Values(Creature creature) =>
        string.Create(CultureInfo.InvariantCulture, $"{creature.Size} {creature.Type}, AC {creature.ArmorClass}, HP {creature.HitPoints}, speed {creature.Speed} ft., challenge {creature.Challenge} ({creature.Experience} XP)");

    private static IEnumerable<RuleEntry> EntriesOf(RulePack pack) =>
    [
        .. pack.Spells.Select(s => new RuleEntry("Spell", s.Name, $"level {s.Level} {s.School}, {s.CastingTime}, range {s.Range}, {s.Duration}", s.Text)),
        .. pack.Creatures.Select(c => new RuleEntry("Creature", c.Name, Values(c), string.Join(' ', [c.Text, .. c.Traits.Select(t => $"{t.Name}. {t.Text}"), .. c.Actions.Select(a => $"{a.Name}. {a.Text}")]))),
        .. pack.Items.Select(i => new RuleEntry("Item", i.Name, string.Join(", ", new[] { i.Category, i.Cost }.Where(v => v.Length > 0)), i.Text)),
        .. pack.Species.SelectMany(s => Features(s.Name, s.Features).Prepend(new RuleEntry(pack.Term("species", "Species"), s.Name, string.Empty, s.Text))),
        .. pack.Classes.SelectMany(c => Features(c.Name, [.. c.Features, .. c.Subclasses.SelectMany(s => s.Features)]).Prepend(new RuleEntry(pack.Term("class", "Class"), c.Name, $"hit die d{c.HitDie}", c.Text))),
        .. pack.Backgrounds.SelectMany(b => Features(b.Name, b.Features).Prepend(new RuleEntry(pack.Term("background", "Background"), b.Name, string.Empty, b.Text))),
        .. pack.Feats.Select(f => new RuleEntry("Feat", f.Name, f.Prerequisite, f.Text)),
        .. pack.Powers.Select(p => new RuleEntry(pack.Term("power", "Power"), p.Name, p.Category, p.Text)),
        .. pack.Conditions.Select(c => new RuleEntry("Condition", c.Name, c.Category, c.Text)),
        .. pack.Chapters.Select(c => new RuleEntry("Chapter", c.Name, c.Category, c.Text)),
    ];

    private static IEnumerable<RuleEntry> Features(string owner, IEnumerable<RuleFeature> features) => features.Select(f => new RuleEntry("Feature", f.Name, $"{owner}, level {f.Level}", f.Text));

    private static string Describe(RuleEntry entry, IReadOnlyList<string> words) =>
        $"{entry.Category}: {entry.Name}{(entry.Values.Length > 0 ? $" ({entry.Values})" : string.Empty)}\n{TextSearch.Extract(entry.Text, words, ExtractLength)}".TrimEnd();

    private string Search([Description("Words to look for, in the language of the rule book, for example the name of a spell.")] string query)
    {
        var words = TextSearch.Words(query);
        if (words.Count == 0)
        {
            return "Say what to look for.";
        }

        var hits = EntriesOf(session.Pack)
            .Select(e => (Entry: e, Score: TextSearch.Score(words, e.Name, e.Text)))
            .Where(h => h.Score > 0)
            .OrderByDescending(h => h.Score)
            .Take(MaxHits)
            .ToList();
        return hits.Count == 0 ? "The rule book has nothing about this. Try other words." : string.Join("\n\n", [$"{Quantity.Of(hits.Count, "rule")}:", .. hits.Select(h => Describe(h.Entry, words))]);
    }
}
