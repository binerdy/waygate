namespace Waygate.Core.Dice;

public sealed record DiceRoll(string Expression, IReadOnlyList<DieResult> Dice, int Modifier, int Total, RollMode Mode = RollMode.Normal)
{
    private const int Low = 2;

    public int Natural => this.Dice.FirstOrDefault(d => d is { Sides: 20, IsDropped: false })?.Value ?? 0;

    public DiceRoll Plus(DiceRoll added)
    {
        ArgumentNullException.ThrowIfNull(added);
        var sign = added.Expression is ['-', ..] ? string.Empty : "+";
        return this with { Expression = $"{this.Expression}{sign}{added.Expression}", Dice = [.. this.Dice, .. added.Dice], Modifier = this.Modifier + added.Modifier, Total = this.Total + added.Total };
    }

    // Counts the die as this number if it shows less.
    public DiceRoll WithNaturalAtLeast(int number)
    {
        var added = number - this.Natural;
        return this.Natural == 0 || added <= 0
            ? this
            : this with { Dice = [.. this.Dice.Select(d => d is { Sides: 20, IsDropped: false } ? d with { Value = number } : d)], Total = this.Total + added };
    }

    public DiceRoll WithLowDiceRerolled(IDiceSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        List<DieResult> rerolled = [.. this.Dice.Select(d => d is { IsDropped: false, Value: <= Low } ? d with { Value = source.Roll(d.Sides) } : d)];
        return this with { Dice = rerolled, Total = this.Total + rerolled.Zip(this.Dice).Sum(p => p.First.Value - p.Second.Value) };
    }
}
