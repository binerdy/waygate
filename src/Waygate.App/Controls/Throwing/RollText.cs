using System.Globalization;
using Waygate.Core.Dice;

namespace Waygate.App.Controls.Throwing;

internal static class RollText
{
    private const int MostListed = 10;

    private static readonly HashSet<string> Bad = new(["Miss", "Failed", "Failure", "Lost"], StringComparer.OrdinalIgnoreCase);

    public static bool IsBad(string outcome) => Bad.Contains(outcome);

    // Kept dice first, dropped ones in brackets, then the bonus: "14 (9) + 3".
    public static List<(string Text, bool IsDropped)> Breakdown(DiceRoll roll)
    {
        var kept = roll.Dice.Where(d => !d.IsDropped).Select(d => d.Value).ToList();
        if (kept.Count == 0 || Math.Abs(kept.Sum() + roll.Modifier - roll.Total) > 0)
        {
            return [(roll.Expression, false)];
        }

        var parts = new List<(string Text, bool IsDropped)>
        {
            (kept.Count > MostListed ? Tr($"{Text(kept.Count)} dice: {Text(kept.Sum())}") : string.Join(" + ", kept.Select(Text)), false),
        };
        var dropped = roll.Dice.Where(d => d.IsDropped).Select(d => d.Value).ToList();
        if (dropped.Count is > 0 and <= MostListed)
        {
            parts.Add(($" ({string.Join(", ", dropped.Select(Text))})", true));
        }

        if (roll.Modifier != 0)
        {
            parts.Add((roll.Modifier > 0 ? $" + {Text(roll.Modifier)}" : $" − {Text(-roll.Modifier)}", false));
        }

        return parts;
    }

    public static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);
}
