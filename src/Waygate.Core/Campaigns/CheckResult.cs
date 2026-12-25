using Waygate.Core.Dice;

namespace Waygate.Core.Campaigns;

public sealed record CheckResult(string CharacterId, DiceRoll Roll, bool? IsSuccess, bool IsPhysical = false, bool IsOverridden = false)
{
    public CheckWay? Way { get; init; }

    // Names of everything that helped.
    public IReadOnlyList<string> Helped { get; init; } = [];

    // Something can still turn it around, and the player has not decided yet.
    public bool IsUndecided { get; init; }
}
