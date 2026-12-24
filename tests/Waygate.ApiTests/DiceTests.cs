using Waygate.ApiTests.Support;
using Waygate.Core.Dice;

namespace Waygate.ApiTests;

public sealed class DiceTests
{
    [Theory]
    [InlineData("2d6+3", "2d6+3")]
    [InlineData("d20", "1d20")]
    [InlineData(" 1D8 - 1 ", "1d8-1")]
    [InlineData("4d6kh3", "4d6kh3")]
    [InlineData("1d6+1d4+2", "1d6+1d4+2")]
    [InlineData("5", "5")]
    public void ExpressionsAreRead(string text, string expected) => Assert.Equal(expected, DiceExpression.Parse(text).ToString());

    [Theory]
    [InlineData("")]
    [InlineData("banana")]
    [InlineData("0d6")]
    [InlineData("999d6")]
    [InlineData("2d1")]
    [InlineData("2d6++1")]
    [InlineData("99999999999d6")]
    public void NonsenseIsRejected(string text) => Assert.False(DiceExpression.TryParse(text, out _));

    [Fact]
    public void KeepHighestDropsTheLowest()
    {
        var roll = DiceExpression.Parse("4d6kh3").Roll(new ScriptedDice(3, 1, 6, 5));

        Assert.Equal(14, roll.Total);
        Assert.Equal(1, Assert.Single(roll.Dice, d => d.IsDropped).Value);
    }

    [Theory]
    [InlineData(RollMode.Advantage, 17)]
    [InlineData(RollMode.Disadvantage, 4)]
    public void AdvantageRollsTwoD20(RollMode mode, int natural)
    {
        var roll = DiceExpression.D20(2).Roll(new ScriptedDice(4, 17), mode);

        Assert.Equal(natural, roll.Natural);
        Assert.Equal(natural + 2, roll.Total);
        Assert.Equal(2, roll.Dice.Count);
    }

    [Fact]
    public void RealDiceAreFairEnough()
    {
        var dice = new CryptoDiceSource();
        var counts = Enumerable.Range(0, 20_000).Select(_ => dice.Roll(20)).GroupBy(v => v).ToDictionary(g => g.Key, g => g.Count());

        Assert.Equal(Enumerable.Range(1, 20), counts.Keys.Order());
        Assert.All(counts.Values, c => Assert.InRange(c, 800, 1200));
    }
}
