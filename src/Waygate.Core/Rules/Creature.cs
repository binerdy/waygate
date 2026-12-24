namespace Waygate.Core.Rules;

public sealed record Creature
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public string Category { get; init; } = string.Empty;

    public string Text { get; init; } = string.Empty;

    public string Size { get; init; } = "Medium";

    public string Type { get; init; } = string.Empty;

    public string Alignment { get; init; } = string.Empty;

    public int ArmorClass { get; init; } = 10;

    public int HitPoints { get; init; } = 4;

    public string HitDice { get; init; } = "1d8";

    public int Speed { get; init; } = 30;

    public string SpeedText { get; init; } = string.Empty;

    public AbilityScores Abilities { get; init; } = new();

    public IReadOnlyDictionary<Ability, int> Saves { get; init; } = new Dictionary<Ability, int>();

    public string SkillsText { get; init; } = string.Empty;

    public string SensesText { get; init; } = string.Empty;

    public string LanguagesText { get; init; } = string.Empty;

    public IReadOnlyList<string> Resistances { get; init; } = [];

    public IReadOnlyList<string> Vulnerabilities { get; init; } = [];

    public IReadOnlyList<string> Immunities { get; init; } = [];

    public IReadOnlyList<string> ConditionImmunities { get; init; } = [];

    public double Challenge { get; init; }

    public int Experience { get; init; }

    public int AttacksPerAction { get; init; } = 1;

    public IReadOnlyList<RuleFeature> Traits { get; init; } = [];

    public IReadOnlyList<ActionDefinition> Actions { get; init; } = [];
}
