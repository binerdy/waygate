using Waygate.Core.Dice;

namespace Waygate.Core.Rules;

// What a triggered action does to the roll, the blow or the move that triggered it.
public sealed record RollChange
{
    // Added to the roll, for example 1d4, -1d6 or half-proficiency.
    public string? Bonus { get; init; }

    public IReadOnlyList<string> BonusByLevel { get; init; } = [];

    public RollMode Mode { get; init; }

    public bool Rerolls { get; init; }

    public int? AtLeast { get; init; }

    public bool Succeeds { get; init; }

    public string? ReducesDamage { get; init; }

    // Half the damage at worst, and none when half would remain.
    public bool AvoidsDamage { get; init; }

    public bool StaysUp { get; init; }

    public int WeaponDice { get; init; }

    public bool StopsMovement { get; init; }

    // Stops the spell; one of a higher level only with a check.
    public bool Counters { get; init; }

    // Answers with one of the own melee attacks.
    public bool Strikes { get; init; }
}
