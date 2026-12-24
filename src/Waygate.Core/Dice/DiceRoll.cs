namespace Waygate.Core.Dice;

public sealed record DiceRoll(string Expression, IReadOnlyList<DieResult> Dice, int Modifier, int Total, RollMode Mode = RollMode.Normal)
{
    public int Natural => this.Dice.FirstOrDefault(d => d is { Sides: 20, IsDropped: false })?.Value ?? 0;
}
