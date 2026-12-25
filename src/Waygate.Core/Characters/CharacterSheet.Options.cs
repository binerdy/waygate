using Waygate.Core.Rules;

namespace Waygate.Core.Characters;

// What the level and the class of the hero leave open to choose from.
public sealed partial class CharacterSheet
{
    public int HighestSpellLevel => this.Slots.Select(s => s.Level).DefaultIfEmpty(0).Max();

    public IReadOnlyList<Skill> SkillOptions => this.Class is { } chosen
        ? [.. this.Pack.Skills.Where(s => !this.GrantedSkills.Contains(s.Id) && (chosen.SkillChoices.Count == 0 || this.SkillChoices > chosen.SkillChoiceCount || chosen.SkillChoices.Contains(s.Id)))]
        : [];

    public IReadOnlyList<Spell> SpellOptions => this.Class is { SpellAbility: not null } chosen
        ? [.. this.Pack.Spells.Where(s => s.Level <= this.HighestSpellLevel && (s.Classes.Count == 0 || this.FeatureEffects.Any(e => e.LearnsFromAnyClass) || s.Classes.Contains(chosen.Id) || s.Classes.Contains(chosen.Name)))]
        : [];
}
