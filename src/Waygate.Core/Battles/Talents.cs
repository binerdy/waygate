using Waygate.Core.Rules;

namespace Waygate.Core.Battles;

// What the features of a hero change while fighting.
public sealed record Talents
{
    public int CriticalFrom { get; init; } = 20;

    public int ExtraCriticalDice { get; init; }

    public int SneakAttackDice { get; init; }

    public IReadOnlyList<DamagePart> WeaponDamage { get; init; } = [];

    public DamagePart? WeaponBonus { get; init; }

    public bool IsWeaponBonusForWounded { get; init; }

    public bool RerollsOnes { get; init; }

    public bool Evades { get; init; }

    public string? StaysUpWith { get; init; }

    public IReadOnlyList<Ability> SaveAdvantages { get; init; } = [];

    public IReadOnlyList<Ability> SpellSaveAdvantages { get; init; } = [];

    public IReadOnlyList<string> AdvantageAgainst { get; init; } = [];
}
