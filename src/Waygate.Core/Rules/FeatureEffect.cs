namespace Waygate.Core.Rules;

// What a feature changes by itself. Whatever is missing here stays text that people have to remember.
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

    public IReadOnlyList<Ability> SaveAdvantages { get; init; } = [];

    public IReadOnlyList<Ability> SpellSaveAdvantages { get; init; } = [];

    // Conditions and damage types that saving throws against them have advantage for.
    public IReadOnlyList<string> AdvantageAgainst { get; init; } = [];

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

    public int ExtraCriticalDice { get; init; }

    public IReadOnlyList<int> SneakAttackDiceByLevel { get; init; } = [];

    // Extra damage of every weapon hit.
    public DamagePart? WeaponDamage { get; init; }

    // Extra damage of the first weapon hit in each own turn.
    public DamagePart? WeaponBonus { get; init; }

    public bool IsWeaponBonusForWounded { get; init; }

    public bool RerollsOnes { get; init; }

    public bool Evades { get; init; }

    // The resource that keeps somebody on their feet with 1 hit point.
    public string? StaysUpWith { get; init; }

    // The resource that brings back spell slots during a short rest.
    public string? RecoversSlotsWith { get; init; }
}
