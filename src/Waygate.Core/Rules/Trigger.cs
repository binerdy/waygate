using System.Text.Json.Serialization;

namespace Waygate.Core.Rules;

// The moment and everything that has to be true for it. In packs the moment alone is enough: "trigger": "WhenHit".
[JsonConverter(typeof(TriggerConverter))]
public sealed record Trigger(Moment When)
{
    // Happens without asking anybody.
    public bool IsAutomatic { get; init; }

    public bool IsOncePerTurn { get; init; }

    public bool IsOnOwnTurn { get; init; }

    // All of them have to fit the attack or spell.
    public IReadOnlyList<AttackKind> Kinds { get; init; } = [];

    // Only together with these actions, for example the strikes of a flurry.
    public IReadOnlyList<string> ActionIds { get; init; } = [];

    public int? FoeWithinFeet { get; init; }

    public int? AllyWithinFeet { get; init; }

    // Advantage, or somebody next to the target who also fights it.
    public bool NeedsOpening { get; init; }

    public bool NeedsAllyAtFoe { get; init; }

    public bool NeedsCritical { get; init; }

    public bool NeedsWoundedFoe { get; init; }

    public bool NeedsLowHitPoints { get; init; }

    public int? NaturalUpTo { get; init; }

    public int SmallestFoe { get; init; } = 1;

    // Category or id of something worn or held.
    public string? Holding { get; init; }

    public IReadOnlyList<string> FoeHas { get; init; } = [];

    public IReadOnlyList<Ability> Abilities { get; init; } = [];

    public IReadOnlyList<string> Skills { get; init; } = [];

    // True: only what the hero is trained in, false: only what they are not trained in.
    public bool? IsTrained { get; init; }

    // Conditions and damage types a saving throw is about.
    public IReadOnlyList<string> Against { get; init; } = [];
}
