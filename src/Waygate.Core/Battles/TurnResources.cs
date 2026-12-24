namespace Waygate.Core.Battles;

public sealed record TurnResources
{
    public int FeetLeft { get; init; }

    public bool HasAction { get; init; } = true;

    public bool HasBonusAction { get; init; } = true;

    public int AttacksLeft { get; init; }

    public bool IsDisengaged { get; init; }
}
