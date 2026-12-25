namespace Waygate.Core.Rules;

// Bonuses and save DCs that are null are filled in from whoever uses the action.
public sealed record ActionDefinition
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public string Text { get; init; } = string.Empty;

    public ActionCost Cost { get; init; }

    public Automation Automation { get; init; }

    public bool IsSpell { get; init; }

    public bool IsAttack { get; init; }

    public int? AttackBonus { get; init; }

    // Rolls with this ability alone, as when throwing a flask.
    public Ability? AttackAbility { get; init; }

    public int RangeFeet { get; init; } = 5;

    public int? LongRangeFeet { get; init; }

    public bool IsRanged { get; init; }

    public SaveRequirement? Save { get; init; }

    public IReadOnlyList<DamagePart> Damage { get; init; } = [];

    // Replaces the dice of the first damage as the hero grows.
    public IReadOnlyList<string> DamageByLevel { get; init; } = [];

    public string? Healing { get; init; }

    // "level" and "modifier" stand for the level and the spellcasting modifier of the hero.
    public string? TemporaryHitPoints { get; init; }

    // Takes its numbers from the unarmed strike of the hero.
    public bool IsUnarmedStrike { get; init; }

    // Separate attack rolls that are shared among the targets.
    public IReadOnlyList<int> AttacksByLevel { get; init; } = [];

    public ActionArea? Area { get; init; }

    public bool IsSelfOnly { get; init; }

    public int MaxTargets { get; init; } = 1;

    public IReadOnlyList<string> Conditions { get; init; } = [];

    public IReadOnlyList<string> EndsConditions { get; init; } = [];

    public bool Stabilizes { get; init; }

    // Without one it is a choice on the own turn.
    public Trigger? Trigger { get; init; }

    public RollChange? Change { get; init; }

    public bool IsForOthers { get; init; }

    // Ends the lasting effect it belongs to.
    public bool EndsEffect { get; init; }

    // The carried item it belongs to, and whether one is gone afterwards.
    public string? ItemId { get; init; }

    public bool UsesUpItem { get; init; }

    // Where it comes from, for whoever has to choose.
    public string Source { get; init; } = string.Empty;

    public int ArmorClassBonus { get; init; }

    public bool HalvesDamage { get; init; }

    public int SpellLevel { get; init; }

    public string? HigherLevelDice { get; init; }

    public bool NeedsConcentration { get; init; }

    public string? ResourceId { get; init; }

    public int ResourceCost { get; init; } = 1;

    // For blocks of their own that bring their own number of uses.
    public ResourceDefinition? Limit { get; init; }

    // Goes on for the targets, or for whoever uses it when there are none.
    public LastingEffect? Effect { get; init; }

    // Dice for hit points that are shared out, starting with the weakest, as sleep does.
    public string? HitPointPool { get; init; }

    public bool GrantsAction { get; init; }

    public bool IsPrecise { get; init; }

    public bool UsesStrength { get; init; }

    public bool RerollsLowDamage { get; init; }

    public bool IsOffHand { get; init; }

    // Works while resting, not in a battle.
    public bool IsForRests { get; init; }

    public string UsedBy(string who) => this.IsSpell ? $"{who} casts {this.Name}." : $"{who} uses {this.Name}.";
}
