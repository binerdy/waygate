using Waygate.Core.Catalog;

namespace Waygate.Core.Rules;

public sealed record RulePack
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public string Description { get; init; } = string.Empty;

    public string Attribution { get; init; } = string.Empty;

    // Id of the pack that supplies skills, conditions, items and creatures this one does not define.
    public string? Extends { get; init; }

    public string Theme { get; init; } = "tavern";

    // Renamed vocabulary, for example "species" → "House". Keys: species, class, subclass, background, spell, power, dm.
    public IReadOnlyDictionary<string, string> Terms { get; init; } = new Dictionary<string, string>();

    public IReadOnlyList<Skill> Skills { get; init; } = [];

    public IReadOnlyList<Species> Species { get; init; } = [];

    public IReadOnlyList<ClassDefinition> Classes { get; init; } = [];

    public IReadOnlyList<Background> Backgrounds { get; init; } = [];

    public IReadOnlyList<Feat> Feats { get; init; } = [];

    public IReadOnlyList<Spell> Spells { get; init; } = [];

    public IReadOnlyList<Item> Items { get; init; } = [];

    public IReadOnlyList<Creature> Creatures { get; init; } = [];

    public IReadOnlyList<RuleText> Conditions { get; init; } = [];

    // Special powers a character can own, such as magical fruits.
    public IReadOnlyList<RuleText> Powers { get; init; } = [];

    public IReadOnlyList<RuleText> Chapters { get; init; } = [];

    public string Term(string key, string fallback) => this.Terms.TryGetValue(key, out var term) ? term : fallback;

    public RulePack Over(RulePack basePack)
    {
        ArgumentNullException.ThrowIfNull(basePack);
        return this with
        {
            Skills = Merge(this.Skills, basePack.Skills, s => s.Id),
            Conditions = Merge(this.Conditions, basePack.Conditions, s => s.Id),
            Items = Merge(this.Items, basePack.Items, s => s.Id),
            Creatures = Merge(this.Creatures, basePack.Creatures, s => s.Id),
            Spells = this.Spells.Count > 0 ? [.. this.Spells.Select(s => Complete(s, basePack.FindSpell(s.Id)))] : basePack.Spells,
            Attribution = $"{this.Attribution}\n\n{basePack.Attribution}".Trim(),
        };
    }

    public Skill? FindSkill(string? id) => this.Skills.FirstOrDefault(s => s.Id == id);

    public Species? FindSpecies(string? id) => this.Species.FirstOrDefault(s => s.Id == id);

    public ClassDefinition? FindClass(string? id) => this.Classes.FirstOrDefault(s => s.Id == id);

    public Background? FindBackground(string? id) => this.Backgrounds.FirstOrDefault(s => s.Id == id);

    public Spell? FindSpell(string? id) => this.Spells.FirstOrDefault(s => s.Id == id);

    public Item? FindItem(string? id) => this.Items.FirstOrDefault(s => s.Id == id);

    public string NameOf(InventoryItem item) => item.Name.Length > 0 ? item.Name : this.FindItem(item.ItemId)?.Name ?? "something";

    public Creature? FindCreature(string? id) => this.Creatures.FirstOrDefault(s => s.Id == id);

    // Books that only list a standard spell must not replace the version that works.
    private static Spell Complete(Spell own, Spell? known) =>
        known is not null && own.Action.Automation == Automation.Text ? known with { Level = own.Level, Classes = own.Classes } : own;

    private static List<T> Merge<T>(IReadOnlyList<T> own, IReadOnlyList<T> inherited, Func<T, string> id)
    {
        var known = own.Select(id).ToHashSet();
        return [.. own, .. inherited.Where(i => !known.Contains(id(i)))];
    }
}
