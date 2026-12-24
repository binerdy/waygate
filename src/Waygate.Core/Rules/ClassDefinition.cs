namespace Waygate.Core.Rules;

public sealed record ClassDefinition
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public string Text { get; init; } = string.Empty;

    // The scores that matter most, best first.
    public IReadOnlyList<Ability> MainAbilities { get; init; } = [];

    public int HitDie { get; init; } = 8;

    public IReadOnlyList<Ability> SaveProficiencies { get; init; } = [];

    public int SkillChoiceCount { get; init; } = 2;

    // Skill ids; empty means any skill.
    public IReadOnlyList<string> SkillChoices { get; init; } = [];

    public string ProficiencyText { get; init; } = string.Empty;

    public string EquipmentText { get; init; } = string.Empty;

    public IReadOnlyList<GearPackage> Packages { get; init; } = [];

    public Ability? SpellAbility { get; init; }

    // One row per class level, one column per spell level.
    public IReadOnlyList<IReadOnlyList<int>> SpellSlots { get; init; } = [];

    public bool RecoversSlotsOnShortRest { get; init; }

    public IReadOnlyList<int> CantripsKnown { get; init; } = [];

    public IReadOnlyList<int> SpellsKnown { get; init; } = [];

    public IReadOnlyList<RuleFeature> Features { get; init; } = [];

    public IReadOnlyList<ResourceDefinition> Resources { get; init; } = [];

    public string SubclassTerm { get; init; } = "Subclass";

    public int SubclassLevel { get; init; } = 3;

    public IReadOnlyList<Subclass> Subclasses { get; init; } = [];
}
