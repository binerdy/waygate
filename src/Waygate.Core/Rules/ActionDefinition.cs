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

    public int RangeFeet { get; init; } = 5;

    public int? LongRangeFeet { get; init; }

    public bool IsRanged { get; init; }

    public SaveRequirement? Save { get; init; }

    public IReadOnlyList<DamagePart> Damage { get; init; } = [];

    public string? Healing { get; init; }

    public ActionArea? Area { get; init; }

    public bool IsSelfOnly { get; init; }

    public int MaxTargets { get; init; } = 1;

    public IReadOnlyList<string> Conditions { get; init; } = [];

    public ReactionTrigger Trigger { get; init; }

    public int ArmorClassBonus { get; init; }

    public bool HalvesDamage { get; init; }

    public int SpellLevel { get; init; }

    public string? HigherLevelDice { get; init; }

    public bool NeedsConcentration { get; init; }

    public string? ResourceId { get; init; }

    public int ResourceCost { get; init; } = 1;
}
