using System.Globalization;
using System.Text.RegularExpressions;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Dice;
using Waygate.Core.Rules;

namespace Waygate.Core.Battles;

public static partial class CombatantFactory
{
    public static string IdOf(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return $"hero-{character.Id}";
    }

    public static Combatant From(CharacterSheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        var character = sheet.Character;
        return new Combatant
        {
            Id = IdOf(character),
            Name = character.Name,
            Side = Side.Heroes,
            CharacterId = character.Id,
            PictureId = character.PortraitId,
            Color = "#2F6FB0",
            Speed = sheet.Speed,
            ArmorClass = sheet.ArmorClass,
            MaxHitPoints = sheet.MaxHitPoints,
            HitPoints = character.HitPoints,
            TemporaryHitPoints = character.TemporaryHitPoints,
            Abilities = sheet.Abilities,
            Saves = Enum.GetValues<Ability>().ToDictionary(a => a, sheet.SaveBonus),
            InitiativeBonus = sheet.Initiative,
            AttacksPerAction = sheet.AttacksPerAction,
            Conditions = character.Conditions,
            Actions = [.. sheet.Actions, .. BonusBasics(sheet.Features)],
            Traits = sheet.Features,
            CriticalFrom = sheet.CriticalFrom,
            Gear = sheet.Gear,
            Resistances = sheet.Resistances,
            ConditionImmunities = [.. sheet.FeatureEffects.SelectMany(e => e.ConditionImmunities).Distinct()],
            Skills = sheet.Skills.ToDictionary(s => s.Id, s => s.Bonus),
            TrainedSkills = [.. sheet.Skills.Where(s => s.IsProficient).Select(s => s.Id)],
            PassivePerception = sheet.PassivePerception,
            Effects = character.Effects,
        };
    }

    public static Combatant From(Creature creature, string? name = null, IDiceSource? dice = null, CatalogEntry? entry = null)
    {
        ArgumentNullException.ThrowIfNull(creature);
        var hitPoints = dice is not null && DiceExpression.TryParse(creature.HitDice, out var expression)
            ? Math.Max(1, expression.Roll(dice).Total)
            : creature.HitPoints;
        return new Combatant
        {
            Name = name ?? entry?.Name ?? creature.Name,
            CreatureId = creature.Id,
            EntryId = entry?.Id,
            PictureId = entry?.PictureIds.Count > 0 ? entry.PictureIds[0] : null,
            Size = SizeInCells(creature.Size),
            Speed = creature.Speed,
            ArmorClass = creature.ArmorClass,
            MaxHitPoints = hitPoints,
            HitPoints = hitPoints,
            Abilities = creature.Abilities,
            Saves = Enum.GetValues<Ability>().ToDictionary(a => a, a => creature.Saves.TryGetValue(a, out var bonus) ? bonus : creature.Abilities.Modifier(a)),
            InitiativeBonus = creature.Abilities.Modifier(Ability.Dexterity),
            Challenge = creature.Challenge,
            Experience = creature.Experience > 0 ? creature.Experience : ChallengeTable.ExperienceFor(creature.Challenge),
            AttacksPerAction = Math.Max(1, creature.AttacksPerAction),
            Resistances = creature.Resistances,
            Vulnerabilities = creature.Vulnerabilities,
            Immunities = creature.Immunities,
            ConditionImmunities = creature.ConditionImmunities,
            Skills = SkillsFrom(creature.SkillsText),
            PassivePerception = NumberAfter(creature.SensesText, "passive perception") ?? (10 + creature.Abilities.Modifier(Ability.Wisdom)),
            Actions = [.. creature.Actions, .. creature.Traits.SelectMany(t => t.AllActions), .. BonusBasics(creature.Traits)],
            Traits = creature.Traits,
        };
    }

    public static int SizeInCells(string size) => size?.ToUpperInvariant() switch
    {
        "LARGE" => 2,
        "HUGE" => 3,
        "GARGANTUAN" or "COLOSSAL" => 4,
        _ => 1,
    };

    // Written as "Perception +3, Stealth +6".
    private static Dictionary<string, int> SkillsFrom(string text) => SkillEntry().Matches(text)
        .GroupBy(m => m.Groups["name"].Value.Replace(' ', '-'), StringComparer.OrdinalIgnoreCase)
        .ToDictionary(g => g.Key, g => int.Parse(g.First().Groups["bonus"].Value, CultureInfo.InvariantCulture));

    private static int? NumberAfter(string text, string label)
    {
        var at = text.IndexOf(label, StringComparison.OrdinalIgnoreCase);
        var digits = at < 0 ? string.Empty : string.Concat(text[(at + label.Length)..].SkipWhile(c => !char.IsDigit(c)).TakeWhile(char.IsDigit));
        return int.TryParse(digits, CultureInfo.InvariantCulture, out var number) ? number : null;
    }

    [GeneratedRegex(@"(?<name>[A-Za-z][A-Za-z ]*[A-Za-z])\s*(?<bonus>[+-]\d+)", RegexOptions.ExplicitCapture)]
    private static partial Regex SkillEntry();

    private static IEnumerable<ActionDefinition> BonusBasics(IReadOnlyList<RuleFeature> features)
    {
        var texts = features.Select(f => f.Text).Where(t => t.Contains("bonus action", StringComparison.OrdinalIgnoreCase)).ToList();
        return new[] { (BasicActions.Dash, "Dash"), (BasicActions.Disengage, "Disengage"), (BasicActions.Dodge, "Dodge"), (BasicActions.Hide, "Hide") }
            .Where(a => texts.Exists(t => t.Contains(a.Item2, StringComparison.Ordinal)))
            .Select(a => BasicActions.AsBonus(a.Item1));
    }
}
