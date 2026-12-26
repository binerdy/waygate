using System.Globalization;
using Waygate.Core.Catalog;
using Waygate.Core.Rules;

namespace Waygate.Core.Characters;

public sealed class HeroComparison
{
    private readonly RulePack pack;
    private readonly List<HeroDifference> found = [];

    private HeroComparison(RulePack pack) => this.pack = pack;

    // What is tracked during play, such as hit points, only counts where a player suggests it.
    public static IReadOnlyList<HeroDifference> Between(Character before, Character after, RulePack pack, bool withTracked = false)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        ArgumentNullException.ThrowIfNull(pack);
        var comparison = new HeroComparison(pack);
        comparison.Read(before, after);
        if (withTracked)
        {
            comparison.ReadTracked(before, after);
        }

        return comparison.found;
    }

    private static string Amount(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Amounts(IReadOnlyList<int> values) => string.Join(", ", values.Select(Amount));

    private static string Slots(Character hero) => Amounts([.. hero.SlotsUsed.Take(hero.SlotsUsed.ToList().FindLastIndex(s => s > 0) + 1)]);

    private static string Describe(InventoryItem item)
    {
        var amount = item.Quantity == 1 ? item.Name : string.Create(CultureInfo.InvariantCulture, $"{item.Quantity} × {item.Name}");
        return item.Notes.Length > 0 ? $"{amount} ({item.Notes})" : amount;
    }

    private static Dictionary<string, string> ChoiceNames(CharacterSheet sheet) =>
        sheet.Choices.SelectMany(c => c.Options).DistinctBy(o => o.Id).ToDictionary(o => o.Id, o => o.Name);

    private void Read(Character before, Character after)
    {
        this.Value("Name", before.Name, after.Name);
        this.Value(this.pack.Term("species", "Species"), this.pack.FindSpecies(before.SpeciesId)?.Name, this.pack.FindSpecies(after.SpeciesId)?.Name);
        this.Value(this.pack.Term("class", "Class"), this.pack.FindClass(before.ClassId)?.Name, this.pack.FindClass(after.ClassId)?.Name);
        this.Value("Subclass", this.Subclass(before), this.Subclass(after));
        this.Value("Background", this.pack.FindBackground(before.BackgroundId)?.Name, this.pack.FindBackground(after.BackgroundId)?.Name);
        foreach (var ability in Enum.GetValues<Ability>())
        {
            this.Value(ability.ToString(), Amount(before.BaseAbilities[ability]), Amount(after.BaseAbilities[ability]));
        }

        this.Value("Rolled hit points", Amounts(before.HitPointRolls), Amounts(after.HitPointRolls));
        this.List("Ability bonuses", before.FreeSpeciesBonuses, after.FreeSpeciesBonuses, a => a.ToString());
        this.List("Ability improvements", before.Improvements, after.Improvements, a => a.ToString());
        this.List("Skills", before.SkillIds, after.SkillIds, id => this.pack.FindSkill(id)?.Name);
        this.List("Expertise", before.ExpertiseIds, after.ExpertiseIds, id => this.pack.FindSkill(id)?.Name);
        var choices = ChoiceNames(new CharacterSheet(before, this.pack));
        foreach (var (id, name) in ChoiceNames(new CharacterSheet(after, this.pack)))
        {
            choices.TryAdd(id, name);
        }

        this.List("Choices", before.ChoiceIds, after.ChoiceIds, choices.GetValueOrDefault);
        this.List("Feats", before.FeatIds, after.FeatIds, id => this.pack.Feats.FirstOrDefault(f => f.Id == id)?.Name);
        this.List(this.pack.Term("power", "Power"), before.PowerIds, after.PowerIds, id => this.pack.Powers.FirstOrDefault(p => p.Id == id)?.Name);
        this.List("Spells", before.SpellIds, after.SpellIds, id => this.pack.FindSpell(id)?.Name);
        this.List("Belongings", [.. before.Inventory.Select(Describe)], [.. after.Inventory.Select(Describe)], text => text);
        this.List("Equipped", [.. before.Inventory.Where(i => i.IsEquipped).Select(i => i.Name)], [.. after.Inventory.Where(i => i.IsEquipped).Select(i => i.Name)], text => text);
        this.Value("Gold", Amount(before.Gold), Amount(after.Gold));
        this.Value("Portrait", before.PortraitId, after.PortraitId);
        this.Value("Appearance", before.Appearance, after.Appearance);
        this.Value("Background story", before.Backstory, after.Backstory);
        this.Value("Personality", before.Personality, after.Personality);
        this.List("Weaknesses", before.Weaknesses, after.Weaknesses, text => text);
    }

    private void ReadTracked(Character before, Character after)
    {
        this.Value("Hit points", Amount(before.HitPoints), Amount(after.HitPoints));
        this.Value("Temporary hit points", Amount(before.TemporaryHitPoints), Amount(after.TemporaryHitPoints));
        this.Value("Hit dice used", Amount(before.HitDiceUsed), Amount(after.HitDiceUsed));
        this.Value("Spell slots used", Slots(before), Slots(after));
        var names = new CharacterSheet(after, this.pack).Resources.ToDictionary(r => r.Id, r => r.Name);
        var changed = before.ResourcesUsed.Keys.Union(after.ResourcesUsed.Keys).Where(id => before.ResourcesUsed.GetValueOrDefault(id) != after.ResourcesUsed.GetValueOrDefault(id)).ToList();
        string[] Uses(Character hero) => [.. changed.Select(id => string.Create(CultureInfo.InvariantCulture, $"{names.GetValueOrDefault(id, id)}: {hero.ResourcesUsed.GetValueOrDefault(id)}"))];
        this.List("Uses spent", Uses(before), Uses(after), text => text);
        this.List("Conditions", before.Conditions, after.Conditions, id => this.pack.Conditions.FirstOrDefault(c => c.Id == id)?.Name);
    }

    private string? Subclass(Character hero) => this.pack.FindClass(hero.ClassId)?.Subclasses.FirstOrDefault(s => s.Id == hero.SubclassId)?.Name;

    private void Value(string field, string? before, string? after)
    {
        if ((before ?? string.Empty) != (after ?? string.Empty))
        {
            this.found.Add(new HeroDifference(field, before ?? string.Empty, after ?? string.Empty, [], []));
        }
    }

    private void List<T>(string field, IReadOnlyList<T> before, IReadOnlyList<T> after, Func<T, string?> name)
        where T : notnull
    {
        var gone = before.ToList();
        var added = after.Where(a => !gone.Remove(a)).ToList();
        if (added.Count + gone.Count > 0)
        {
            this.found.Add(new HeroDifference(field, string.Empty, string.Empty, [.. added.Select(Name)], [.. gone.Select(Name)]));
        }

        string Name(T value) => name(value) ?? value.ToString() ?? string.Empty;
    }
}
