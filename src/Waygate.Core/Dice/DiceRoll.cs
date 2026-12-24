namespace Waygate.Core.Dice;

public sealed record DiceRoll(string Expression, IReadOnlyList<DieResult> Dice, int Modifier, int Total, RollMode Mode = RollMode.Normal)
{
    private const int Low = 2;

    public int Natural => this.Dice.FirstOrDefault(d => d is { Sides: 20, IsDropped: false })?.Value ?? 0;

    public DiceRoll WithLowDiceRerolled(IDiceSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        List<DieResult> rerolled = [.. this.Dice.Select(d => d is { IsDropped: false, Value: <= Low } ? d with { Value = source.Roll(d.Sides) } : d)];
        return this with { Dice = rerolled, Total = this.Total + rerolled.Zip(this.Dice).Sum(p => p.First.Value - p.Second.Value) };
    }
}
