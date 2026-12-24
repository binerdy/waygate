using System.Globalization;
using Waygate.Core.Rules;

namespace Waygate.Core.Characters;

public static class CharacterAudit
{
    public static IReadOnlyList<string> Review(CharacterSheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        var issues = new List<string>();
        var character = sheet.Character;
        var pack = sheet.Pack;
        AddIf(issues, string.IsNullOrWhiteSpace(character.Name), "The character has no name.");
        AddIf(issues, sheet.Species is null, $"No {Lower(pack.Term("species", "Species"))} chosen.");
        AddIf(issues, sheet.Class is null, $"No {Lower(pack.Term("class", "Class"))} chosen.");
        AddIf(issues, sheet.Background is null && pack.Backgrounds.Count > 0, $"No {Lower(pack.Term("background", "Background"))} chosen.");
        AddIf(issues, string.IsNullOrWhiteSpace(character.Backstory), "The background story is empty.");
        AddIf(issues, character.Weaknesses.Count == 0, "No role-playing weakness is set.");
        ReviewAbilities(sheet, issues);
        if (sheet.Class is { } chosen)
        {
            ReviewClass(sheet, chosen, issues);
        }

        return issues;
    }

    private static void ReviewAbilities(CharacterSheet sheet, List<string> issues)
    {
        var character = sheet.Character;
        var chosen = Enum.GetValues<Ability>().Select(a => character.BaseAbilities[a]).Order().ToList();
        if (character.RolledScores.Count == 6)
        {
            AddIf(issues, !chosen.SequenceEqual(character.RolledScores.Order()), "The ability scores differ from the ones that were rolled.");
        }
        else
        {
            AddIf(issues, !chosen.SequenceEqual([8, 10, 12, 13, 14, 15]), "The ability scores were neither rolled nor taken from the standard array.");
        }

        AddIf(issues, sheet.ImprovementPoints < 0, string.Create(CultureInfo.InvariantCulture, $"{Quantity.Of(character.FeatIds.Count, "feat")} chosen; the level grants {(sheet.ImprovementPoints / 2) + character.FeatIds.Count}."));
        var free = sheet.Species?.FreeBonusCount ?? 0;
        AddIf(issues, character.FreeSpeciesBonuses.Count != free, string.Create(CultureInfo.InvariantCulture, $"{character.FreeSpeciesBonuses.Count} of {free} free ability bonuses are assigned."));
        AddIf(issues, character.Improvements.Count != Math.Max(0, sheet.ImprovementPoints), string.Create(CultureInfo.InvariantCulture, $"{character.Improvements.Count} of {Math.Max(0, sheet.ImprovementPoints)} ability improvement points are assigned."));
    }

    private static void ReviewClass(CharacterSheet sheet, ClassDefinition chosen, List<string> issues)
    {
        var character = sheet.Character;
        var level = character.Level;
        AddIf(issues, level >= chosen.SubclassLevel && chosen.Subclasses.Count > 0 && sheet.Subclass is null, $"No {Lower(chosen.SubclassTerm)} chosen.");
        AddIf(issues, character.SkillIds.Count != sheet.SkillChoices, string.Create(CultureInfo.InvariantCulture, $"{Quantity.Of(character.SkillIds.Count, "skill")} chosen; the class grants {sheet.SkillChoices}."));
        AddIf(issues, character.ExpertiseIds.Count != sheet.ExpertiseChoices, string.Create(CultureInfo.InvariantCulture, $"Expertise in {Quantity.Of(character.ExpertiseIds.Count, "skill")} chosen; the class grants {sheet.ExpertiseChoices}."));
        issues.AddRange(sheet.Choices.Where(c => c.ChosenIds.Count != c.Count).Select(c => string.Create(CultureInfo.InvariantCulture, $"{c.Name}: {c.ChosenIds.Count} of {c.Count} chosen.")));
        var foreign = character.SkillIds.Where(s => chosen.SkillChoices.Count > 0 && !chosen.SkillChoices.Contains(s)).Select(s => sheet.Pack.FindSkill(s)?.Name ?? s).ToList();
        AddIf(issues, foreign.Count > sheet.SkillChoices - chosen.SkillChoiceCount, $"Not on the class skill list: {string.Join(", ", foreign)}.");
        var spells = character.SpellIds.Select(sheet.Pack.FindSpell).OfType<Spell>().ToList();
        CountSpells(issues, "cantrip", spells.Count(s => s.Level == 0), chosen.CantripsKnown, level, sheet.FeatureEffects.Sum(e => e.CantripChoices));
        CountSpells(issues, "spell", spells.Count(s => s.Level > 0), chosen.SpellsKnown, level, sheet.FeatureEffects.Sum(e => e.SpellChoices));
        var highest = sheet.Slots.Select(s => s.Level).DefaultIfEmpty(0).Max();
        var tooHigh = spells.Where(s => s.Level > highest).Select(s => s.Name).ToList();
        AddIf(issues, tooHigh.Count > 0, $"No slots for these spells yet: {string.Join(", ", tooHigh)}.");
    }

    private static void CountSpells(List<string> issues, string label, int count, IReadOnlyList<int> limits, int level, int extra)
    {
        // Classes that prepare their spells every day have no limit here.
        if (extra == 0 && limits.Count < level)
        {
            return;
        }

        var granted = extra + (limits.Count >= level ? limits[level - 1] : 0);
        AddIf(issues, count != granted, string.Create(CultureInfo.InvariantCulture, $"{Quantity.Of(count, label)} chosen; the class grants {granted}."));
    }

    private static void AddIf(List<string> issues, bool condition, string text)
    {
        if (condition)
        {
            issues.Add(text);
        }
    }

    private static string Lower(string text) => text.Length == 0 ? text : char.ToLowerInvariant(text[0]) + text[1..];
}
