using System.Globalization;
using Waygate.Core.Dice;
using Waygate.Core.Rules;
using Waygate.PackImport.Reading;

namespace Waygate.PackImport.Checks;

internal static class PackProblems
{
    private static readonly HashSet<string> DamageTypes = ["acid", "bludgeoning", "cold", "fire", "force", "lightning", "necrotic", "piercing", "poison", "psychic", "radiant", "slashing", "thunder"];

    public static IReadOnlyList<string> In(RulePack pack) =>
    [
        .. Duplicates("skill", pack.Skills.Select(s => s.Id)),
        .. Duplicates("species", pack.Species.Select(s => s.Id)),
        .. Duplicates("class", pack.Classes.Select(s => s.Id)),
        .. Duplicates("background", pack.Backgrounds.Select(s => s.Id)),
        .. Duplicates("feat", pack.Feats.Select(s => s.Id)),
        .. Duplicates("spell", pack.Spells.Select(s => s.Id)),
        .. Duplicates("item", pack.Items.Select(s => s.Id)),
        .. Duplicates("creature", pack.Creatures.Select(s => s.Id)),
        .. Duplicates("power", pack.Powers.Select(s => s.Id)),
        .. Duplicates("chapter", pack.Chapters.Select(s => s.Id)),
        .. pack.Species.SelectMany(s => Features($"species {s.Id}", s.Features, [])),
        .. pack.Classes.SelectMany(Class),
        .. pack.Backgrounds.SelectMany(b => Features($"background {b.Id}", b.Features, []).Concat(b.Skills.Count is 0 or > 4 ? [$"background {b.Id}: {b.Skills.Count.ToString(CultureInfo.InvariantCulture)} skills"] : []).Concat(Skills($"background {b.Id}", b.Skills))),
        .. Empty("feat", pack.Feats.Select(f => (f.Id, f.Text))),
        .. Empty("spell", pack.Spells.Select(f => (f.Id, f.Text))),
        .. Empty("item", pack.Items.Where(i => i.Weapon is null && i.Armor is null).Select(f => (f.Id, f.Text))),
        .. Empty("power", pack.Powers.Select(f => (f.Id, f.Text))),
        .. Empty("chapter", pack.Chapters.Select(f => (f.Id, f.Text))),
        .. pack.Spells.SelectMany(s => Action($"spell {s.Id}", s.Action).Concat(s.Classes.Where(c => pack.FindClass(c) is null).Select(c => $"spell {s.Id}: unknown class '{c}'"))),
        .. pack.Items.Where(i => i.Weapon is not null).SelectMany(i => Dice($"item {i.Id}", i.Weapon!.Damage).Concat(Types($"item {i.Id}", i.Weapon.DamageType))),
        .. pack.Creatures.SelectMany(Creature),
    ];

    private static IEnumerable<string> Class(ClassDefinition definition)
    {
        var where = $"class {definition.Id}";
        if (definition.SaveProficiencies.Count != 2)
        {
            yield return $"{where}: {definition.SaveProficiencies.Count.ToString(CultureInfo.InvariantCulture)} saving throws";
        }

        if (definition.SpellSlots.Count is not (0 or 20) || definition.CantripsKnown.Count is not (0 or 20) || definition.SpellsKnown.Count is not (0 or 20) || definition.Resources.Any(r => r.AmountByLevel.Count != 20))
        {
            yield return $"{where}: a table does not have 20 rows";
        }

        if (!definition.Features.Any(f => f.Name == Improvements.Name) || definition.Subclasses.Count == 0 || definition.EquipmentText.Length == 0 || definition.ProficiencyText.Length == 0)
        {
            yield return $"{where}: improvements, subclasses, equipment or proficiencies are missing";
        }

        foreach (var problem in Skills(where, definition.SkillChoices).Concat(Features(where, definition.Features, definition.Resources)).Concat(definition.Subclasses.SelectMany(s => Features($"{where}/{s.Id}", s.Features, definition.Resources))))
        {
            yield return problem;
        }
    }

    private static IEnumerable<string> Creature(Creature creature)
    {
        var where = $"creature {creature.Id}";
        if (creature.Actions.Count == 0 && creature.Traits.Count == 0)
        {
            yield return $"{where}: no traits and no actions";
        }

        if (creature.ArmorClass is < 1 or > 40 || creature.HitPoints < 1)
        {
            yield return $"{where}: armour class or hit points look wrong";
        }

        foreach (var problem in Dice(where, creature.HitDice)
            .Concat(Duplicates($"{where} action", creature.Actions.Select(a => a.Id)))
            .Concat(creature.Traits.Where(t => t.Text.Length == 0).Select(t => $"{where}: trait {t.Id} has no text"))
            .Concat(creature.Actions.SelectMany(a => Action($"{where}/{a.Id}", a)))
            .Concat(creature.Actions.Where(a => a.IsAttack && a.AttackBonus is null).Select(a => $"{where}/{a.Id}: attack without a bonus"))
            .Concat(creature.Actions.Where(a => a.Save is { Dc: null }).Select(a => $"{where}/{a.Id}: save without a DC"))
            .Concat(creature.ConditionImmunities.Where(c => c != "exhaustion" && !ConditionReader.IsCondition(c)).Select(c => $"{where}: unknown condition '{c}'")))
        {
            yield return problem;
        }
    }

    private static IEnumerable<string> Features(string where, IReadOnlyList<RuleFeature> features, IReadOnlyList<ResourceDefinition> resources) =>
        Duplicates($"{where} feature", features.Select(f => f.Id))
            .Concat(features.Where(f => f.Text.Length == 0).Select(f => $"{where}: feature {f.Id} has no text"))
            .Concat(features.Where(f => f.Level is < 1 or > 20).Select(f => $"{where}: feature {f.Id} has level {f.Level.ToString(CultureInfo.InvariantCulture)}"))
            .Concat(features.Where(f => f.Action is not null).SelectMany(f => Action($"{where}/{f.Id}", f.Action!)))
            .Concat(features.Where(f => f.Action?.ResourceId is { } id && resources.All(r => r.Id != id)).Select(f => $"{where}/{f.Id}: unknown resource"));

    private static IEnumerable<string> Action(string where, ActionDefinition action)
    {
        var problems = action.Damage.SelectMany(d => Dice(where, d.Dice).Concat(Types(where, d.Type)))
            .Concat(action.Healing is { } healing ? Dice(where, healing) : [])
            .Concat(action.HigherLevelDice is { } more ? Dice(where, more) : [])
            .Concat(action.Conditions.Where(c => !ConditionReader.IsCondition(c)).Select(c => $"{where}: unknown condition '{c}'"));
        return action.Text.Length == 0 ? problems.Append($"{where}: no text") : problems;
    }

    private static IEnumerable<string> Dice(string where, string dice) => DiceExpression.TryParse(dice, out _) ? [] : [$"{where}: '{dice}' is not a dice expression"];

    private static IEnumerable<string> Types(string where, string type) => DamageTypes.Contains(type) ? [] : [$"{where}: unknown damage type '{type}'"];

    private static IEnumerable<string> Skills(string where, IEnumerable<string> skills) => skills.Where(s => !SkillNames.IsKnown(s)).Select(s => $"{where}: unknown skill '{s}'");

    private static IEnumerable<string> Empty(string kind, IEnumerable<(string Id, string Text)> entries) => entries.Where(e => e.Text.Length == 0).Select(e => $"{kind} {e.Id}: no text");

    private static IEnumerable<string> Duplicates(string kind, IEnumerable<string> ids) => ids.GroupBy(i => i).Where(g => g.Count() > 1 || g.Key.Length == 0).Select(g => $"{kind}: id '{g.Key}' is used {g.Count().ToString(CultureInfo.InvariantCulture)} times");
}
