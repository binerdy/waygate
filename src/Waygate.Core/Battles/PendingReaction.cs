using Waygate.Core.Dice;
using Waygate.Core.Rules;

namespace Waygate.Core.Battles;

public sealed record PendingReaction
{
    public string Id { get; init; } = Ids.New();

    public ReactionTrigger Trigger { get; init; }

    public required string ReactorId { get; init; }

    public required string SourceId { get; init; }

    public IReadOnlyList<string> ActionIds { get; init; } = [];

    // WhenHit: the attack waiting for an answer.
    public string? AttackActionId { get; init; }

    public DiceRoll? AttackRoll { get; init; }

    public int SpellLevel { get; init; }

    public Ability? SaveAbility { get; init; }

    // SavingThrow: what happens if it fails.
    public IReadOnlyList<DealtDamage> Damage { get; init; } = [];

    public string Question { get; init; } = string.Empty;
}
