using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Rules;

namespace Waygate.Core.Characters;

public sealed record Character : Document
{
    public string Name { get; init; } = string.Empty;

    public string? MemberId { get; init; }

    public bool IsActive { get; init; } = true;

    public CharacterStatus Status { get; init; }

    // Played before: origin, class and scores stay when a new level opens the sheet again.
    public bool IsSettled { get; init; }

    public string? SpeciesId { get; init; }

    public string? ClassId { get; init; }

    public string? SubclassId { get; init; }

    public string? BackgroundId { get; init; }

    public int Level { get; init; } = 1;

    public int Experience { get; init; }

    // Six results rolled by the hub, so the Dungeon Master can trust them.
    public IReadOnlyList<int> RolledScores { get; init; } = [];

    public AbilityScores BaseAbilities { get; init; } = new();

    public IReadOnlyList<Ability> FreeSpeciesBonuses { get; init; } = [];

    // One entry per +1 gained from Ability Score Improvement features.
    public IReadOnlyList<Ability> Improvements { get; init; } = [];

    public IReadOnlyList<string> SkillIds { get; init; } = [];

    // Chosen options of features, such as a fighting style.
    public IReadOnlyList<string> ChoiceIds { get; init; } = [];

    public IReadOnlyList<string> ExpertiseIds { get; init; } = [];

    public IReadOnlyList<string> FeatIds { get; init; } = [];

    public IReadOnlyList<string> SpellIds { get; init; } = [];

    public IReadOnlyList<string> PowerIds { get; init; } = [];

    // Hit points gained at level 2, 3, …; level 1 is always the maximum.
    public IReadOnlyList<int> HitPointRolls { get; init; } = [];

    public int? MaxHitPointsOverride { get; init; }

    public int? ArmorClassOverride { get; init; }

    public int HitPoints { get; init; }

    public int TemporaryHitPoints { get; init; }

    public IReadOnlyList<string> Conditions { get; init; } = [];

    public IReadOnlyList<LastingEffect> Effects { get; init; } = [];

    public IReadOnlyList<int> SlotsUsed { get; init; } = [];

    public IReadOnlyDictionary<string, int> ResourcesUsed { get; init; } = new Dictionary<string, int>();

    public int HitDiceUsed { get; init; }

    public IReadOnlyList<InventoryItem> Inventory { get; init; } = [];

    public int Gold { get; init; }

    public string? PortraitId { get; init; }

    public string Appearance { get; init; } = string.Empty;

    public string Backstory { get; init; } = string.Empty;

    public string Personality { get; init; } = string.Empty;

    public IReadOnlyList<string> Weaknesses { get; init; } = [];

    public IReadOnlyList<ReviewComment> Comments { get; init; } = [];

    // Extra actions the Dungeon Master granted by hand.
    public IReadOnlyList<ActionDefinition> ExtraActions { get; init; } = [];

    public Character WithUsed(string resourceId, int amount) => this with
    {
        ResourcesUsed = new Dictionary<string, int>(this.ResourcesUsed) { [resourceId] = this.ResourcesUsed.GetValueOrDefault(resourceId) + amount },
    };

    public Character WithHitPoints(int hitPoints) => this with
    {
        HitPoints = hitPoints,
        Conditions = this.HitPoints <= 0 && hitPoints > 0 ? [.. this.Conditions.Where(c => c != Combatant.Unconscious)] : this.Conditions,
    };
}
