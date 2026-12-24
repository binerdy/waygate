using System.Globalization;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;
using Waygate.Core.Dice;

namespace Waygate.App.Controls.Throwing;

internal static class DiceCast
{
    public const int MostBodies = 20;

    public static List<ShownDie> For(IReadOnlyList<DiceThrow> throws, string font)
    {
        var share = Math.Max(1, MostBodies / Math.Max(1, throws.Count));
        return [.. throws.SelectMany((t, i) => For(t, i, font).OrderBy(d => d.IsDropped).Take(share)).Take(MostBodies)];
    }

    public static DieLook Look(int sides, int value, DieMaterial material, string font) => sides switch
    {
        4 or 6 or 8 or 10 or 12 or 20 => new DieLook(Solid.For(sides), material, DieLook.Numbers(sides), font, Math.Clamp(value, 1, sides)),
        _ => new DieLook(Solid.For(Solid.CoinSides), material, ["0", Text(value), Text(OtherSide(sides, value))], font, 1),
    };

    private static IEnumerable<ShownDie> For(DiceThrow thrown, int index, string font)
    {
        var material = DieMaterial.Of(DiceSkin.Find(thrown.SkinId));
        foreach (var die in thrown.Roll.Dice)
        {
            if (die.Sides != 100)
            {
                yield return new ShownDie(Look(die.Sides, die.Value, material, font), die.IsDropped, index);
                continue;
            }

            // Percentile dice: one for the tens, one for the units, and 00 with 0 means one hundred.
            var (tens, units) = Math.DivRem(die.Value % 100, 10);
            string[] tensLabels = [.. Enumerable.Range(0, 11).Select(n => n is 0 or 10 ? "00" : Text(n * 10))];
            string[] unitLabels = [.. Enumerable.Range(0, 11).Select(n => Text(n % 10))];
            yield return new ShownDie(new DieLook(Solid.For(10), material, tensLabels, font, tens == 0 ? 10 : tens), die.IsDropped, index);
            yield return new ShownDie(new DieLook(Solid.For(10), material, unitLabels, font, units == 0 ? 10 : units), die.IsDropped, index);
        }
    }

    private static int OtherSide(int sides, int value) => value == sides ? 1 : sides;

    private static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);
}
