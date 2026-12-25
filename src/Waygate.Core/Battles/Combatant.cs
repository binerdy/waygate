using System.Text.Json.Serialization;
using Waygate.Core.Catalog;
using Waygate.Core.Rules;

namespace Waygate.Core.Battles;

public sealed record Combatant
{
    public const string Unconscious = "unconscious";

    public string Id { get; init; } = Ids.New();

    public string Name { get; init; } = string.Empty;

    public Side Side { get; init; } = Side.Foes;

    public string? CharacterId { get; init; }

    public string? CreatureId { get; init; }

    public string? EntryId { get; init; }

    public string? PictureId { get; init; }

    public string Color { get; init; } = "#A23B2A";

    public bool IsHidden { get; init; }

    public Cell? Cell { get; init; }

    public int Size { get; init; } = 1;

    public int Speed { get; init; } = 30;

    public int ArmorClass { get; init; } = 10;

    public int MaxHitPoints { get; init; } = 1;

    public int HitPoints { get; init; } = 1;

    public int TemporaryHitPoints { get; init; }

    // What players see instead of numbers for combatants that are not theirs.
    public string Health { get; init; } = string.Empty;

    public AbilityScores Abilities { get; init; } = new();

    public IReadOnlyDictionary<Ability, int> Saves { get; init; } = new Dictionary<Ability, int>();

    public int InitiativeBonus { get; init; }

    public int? Initiative { get; init; }

    public double Challenge { get; init; }

    public int Experience { get; init; }

    public int AttacksPerAction { get; init; } = 1;

    public IReadOnlyList<string> Conditions { get; init; } = [];

    public IReadOnlyList<string> Resistances { get; init; } = [];

    public IReadOnlyList<string> Vulnerabilities { get; init; } = [];

    public IReadOnlyList<string> Immunities { get; init; } = [];

    public IReadOnlyList<string> ConditionImmunities { get; init; } = [];

    public IReadOnlyList<ActionDefinition> Actions { get; init; } = [];

    public IReadOnlyList<RuleFeature> Traits { get; init; } = [];

    // The lowest result of the die that is a critical hit with a weapon.
    public int CriticalFrom { get; init; } = 20;

    // Ids and categories of what is worn, held or carried.
    public IReadOnlyList<string> Gear { get; init; } = [];

    public IReadOnlyDictionary<string, int> Skills { get; init; } = new Dictionary<string, int>();

    public IReadOnlyList<string> TrainedSkills { get; init; } = [];

    public int PassivePerception { get; init; } = 10;

    public IReadOnlyList<LastingEffect> Effects { get; init; } = [];

    // What caused a condition, so that it can end again.
    public IReadOnlyList<Hold> Holds { get; init; } = [];

    public string? HelpedById { get; init; }

    // Round and turn in which something last came into play: once per turn means every turn, also somebody else's.
    public IReadOnlyDictionary<string, string> LastUsed { get; init; } = new Dictionary<string, string>();

    public TurnResources Turn { get; init; } = new();

    public bool HasReaction { get; init; } = true;

    public bool IsDodging { get; init; }

    public int ArmorClassBonusUntilTurn { get; init; }

    public string? ConcentratesOn { get; init; }

    public int DeathSaveSuccesses { get; init; }

    public int DeathSaveFailures { get; init; }

    public bool IsDead { get; init; }

    [JsonIgnore]
    public bool IsDown => this.HitPoints <= 0;

    [JsonIgnore]
    public bool IsStable => this.IsDown && this.DeathSaveSuccesses >= 3;

    public int SkillBonus(string skillId, Ability ability) =>
        this.Skills.Where(s => s.Key.Equals(skillId, StringComparison.OrdinalIgnoreCase)).Select(s => (int?)s.Value).FirstOrDefault() ?? this.Abilities.Modifier(ability);

    public Combatant Without(string conditionId) => this with
    {
        Conditions = [.. this.Conditions.Where(c => c != conditionId)],
        Holds = [.. this.Holds.Where(h => h.ConditionId != conditionId)],
    };

    public Combatant WithHitPoints(int hitPoints) => this.IsDown && hitPoints > 0
        ? this with { HitPoints = hitPoints, DeathSaveFailures = 0, DeathSaveSuccesses = 0, Conditions = [.. this.Conditions.Where(c => c != Unconscious)] }
        : this with { HitPoints = hitPoints };

    public bool Has(string conditionId) => this.Conditions.Contains(conditionId);
}
