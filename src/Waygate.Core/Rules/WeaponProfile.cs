namespace Waygate.Core.Rules;

public sealed record WeaponProfile
{
    public string Damage { get; init; } = "1d4";

    public string DamageType { get; init; } = "bludgeoning";

    public bool IsFinesse { get; init; }

    public bool IsRanged { get; init; }

    public int ReachFeet { get; init; } = 5;

    public int RangeFeet { get; init; }

    public int LongRangeFeet { get; init; }

    public int Bonus { get; init; }
}
