namespace Waygate.Core.Rules;

// What is always there. Whatever needs a moment is a trigger; the rest stays text that people have to remember.
public sealed record FeatureEffect
{
    public IReadOnlyList<string> Skills { get; init; } = [];

    public int SkillChoices { get; init; }

    public int ExpertiseChoices { get; init; }

    public int CantripChoices { get; init; }

    public int SpellChoices { get; init; }

    public bool LearnsFromAnyClass { get; init; }

    // Spells known without choosing them.
    public IReadOnlyList<string> Spells { get; init; } = [];

    public IReadOnlyList<Ability> Saves { get; init; } = [];

    public IReadOnlyList<string> Resistances { get; init; } = [];

    public IReadOnlyList<string> ConditionImmunities { get; init; } = [];

    // Added to healing spells, together with the level of the spell.
    public int SpellHealing { get; init; }

    public int HitPointsPerLevel { get; init; }

    public int Speed { get; init; }

    // Dexterity is added; the highest one counts.
    public int? UnarmoredArmorClass { get; init; }

    public IReadOnlyList<string> UnarmedDiceByLevel { get; init; } = [];

    // Spells or damage types whose damage grows by the spellcasting ability.
    public IReadOnlyList<string> AddsSpellAbilityTo { get; init; } = [];

    public int ArmoredArmorClass { get; init; }

    public int RangedAttack { get; init; }

    public int OneHandedDamage { get; init; }

    public bool RerollsLowDamage { get; init; }

    public bool StrengthensOffHand { get; init; }

    // The lowest result of the die that is a critical hit with a weapon.
    public int CriticalFrom { get; init; } = 20;

    // The resource that brings back spell slots during a short rest.
    public string? RecoversSlotsWith { get; init; }
}
