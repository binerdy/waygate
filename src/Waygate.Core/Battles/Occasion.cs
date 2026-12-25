using Waygate.Core.Dice;
using Waygate.Core.Rules;

namespace Waygate.Core.Battles;

// Something that is just happening, with everything needed to go on once those it triggers have answered.
public sealed record Occasion
{
    public required string SourceId { get; init; }

    public required string TargetId { get; init; }

    public string? ActionId { get; init; }

    public string Title { get; init; } = string.Empty;

    // The trigger this attack comes from, such as an opportunity attack.
    public string? RuleId { get; init; }

    public DiceRoll? Roll { get; init; }

    public RollMode Mode { get; init; }

    public string? Bonus { get; init; }

    // Turned into a success whatever the dice say.
    public bool IsSure { get; init; }

    // What everybody was told already.
    public bool? WasSuccess { get; init; }

    public int SpellLevel { get; init; }

    public Ability? Ability { get; init; }

    public string? SkillId { get; init; }

    public IReadOnlyList<DealtDamage> Damage { get; init; } = [];

    public IReadOnlyList<AddedRule> Added { get; init; } = [];

    public int Reduced { get; init; }

    public bool IsHalved { get; init; }

    public bool IsCountered { get; init; }

    public IReadOnlyList<string> TargetIds { get; init; } = [];

    // Who was asked at which moment, so that nobody is asked twice.
    public IReadOnlyList<string> Asked { get; init; } = [];
}
