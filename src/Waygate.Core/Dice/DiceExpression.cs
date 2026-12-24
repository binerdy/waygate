using System.Globalization;
using System.Text.RegularExpressions;

namespace Waygate.Core.Dice;

public sealed partial record DiceExpression(IReadOnlyList<DiceTerm> Terms, int Modifier)
{
    private const int MaxDice = 100;

    public static DiceExpression D20(int modifier) => new([new DiceTerm(1, 20, 0, false)], modifier);

    public static bool TryParse(string? text, out DiceExpression expression)
    {
        expression = new DiceExpression([], 0);
        var compact = WhiteSpace().Replace(text ?? string.Empty, string.Empty);
        if (compact.Length == 0 || !Whole().IsMatch(compact))
        {
            return false;
        }

        var terms = new List<DiceTerm>();
        long modifier = 0;
        foreach (var groups in Part().Matches(compact).Select(m => m.Groups))
        {
            var isNegative = groups["sign"].Value == "-";
            if (!groups["sides"].Success)
            {
                if (!int.TryParse(groups["number"].Value, CultureInfo.InvariantCulture, out var number))
                {
                    return false;
                }

                modifier += isNegative ? -number : number;
                continue;
            }

            var count = groups["count"].Length == 0 ? 1 : ParseSmall(groups["count"].Value);
            var sides = ParseSmall(groups["sides"].Value);
            var keep = groups["keep"].Success ? ParseSmall(groups["keep"].Value) : 0;
            if (count is < 1 or > MaxDice || sides is < 2 or > 1000 || keep > count)
            {
                return false;
            }

            terms.Add(new DiceTerm(count, sides, keep, isNegative));
        }

        if (terms.Sum(t => t.Count) > MaxDice || Math.Abs(modifier) > 100_000)
        {
            return false;
        }

        expression = new DiceExpression(terms, (int)modifier);
        return true;
    }

    public static DiceExpression Parse(string text) =>
        TryParse(text, out var expression) ? expression : throw new RuleException($"'{text}' is not a dice expression.");

    public DiceExpression WithDoubledDice() => this with { Terms = [.. this.Terms.Select(t => t with { Count = t.Count * 2, KeepHighest = t.KeepHighest * 2 })] };

    public DiceExpression Plus(int modifier) => this with { Modifier = this.Modifier + modifier };

    public DiceRoll Roll(IDiceSource source, RollMode mode = RollMode.Normal)
    {
        ArgumentNullException.ThrowIfNull(source);
        var dice = new List<DieResult>();
        var total = this.Modifier;
        foreach (var term in this.Terms)
        {
            var isSwung = mode != RollMode.Normal && term is { Count: 1, Sides: 20 };
            var rolled = Enumerable.Range(0, isSwung ? 2 : term.Count).Select(_ => source.Roll(term.Sides)).ToList();
            var keep = term.KeepHighest > 0 ? term.KeepHighest : term.Count;
            var ordered = rolled.Select((value, index) => (value, index));
            var kept = (mode == RollMode.Disadvantage && isSwung ? ordered.OrderBy(r => r.value) : ordered.OrderByDescending(r => r.value))
                .Take(keep)
                .Select(r => r.index)
                .ToHashSet();
            for (var i = 0; i < rolled.Count; i++)
            {
                dice.Add(new DieResult(term.Sides, rolled[i], !kept.Contains(i)));
                if (kept.Contains(i))
                {
                    total += term.IsNegative ? -rolled[i] : rolled[i];
                }
            }
        }

        return new DiceRoll(this.ToString(), dice, this.Modifier, total, mode);
    }

    public override string ToString()
    {
        var text = string.Concat(this.Terms.Select((t, i) =>
            Sign(t, i) +
            string.Create(CultureInfo.InvariantCulture, $"{t.Count}d{t.Sides}") +
            (t.KeepHighest > 0 ? string.Create(CultureInfo.InvariantCulture, $"kh{t.KeepHighest}") : string.Empty)));
        if (this.Modifier != 0 || text.Length == 0)
        {
            text += (this.Modifier >= 0 && text.Length > 0 ? "+" : string.Empty) + this.Modifier.ToString(CultureInfo.InvariantCulture);
        }

        return text;
    }

    private static string Sign(DiceTerm term, int index)
    {
        if (term.IsNegative)
        {
            return "-";
        }

        return index > 0 ? "+" : string.Empty;
    }

    private static int ParseSmall(string text) => int.TryParse(text, CultureInfo.InvariantCulture, out var value) ? value : -1;

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhiteSpace();

    [GeneratedRegex(@"^[+-]?(\d*d\d+(kh\d+)?|\d+)([+-](\d*d\d+(kh\d+)?|\d+))*$", RegexOptions.IgnoreCase)]
    private static partial Regex Whole();

    [GeneratedRegex(@"(?<sign>[+-]?)(?:(?<count>\d*)d(?<sides>\d+)(?:kh(?<keep>\d+))?|(?<number>\d+))", RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture)]
    private static partial Regex Part();
}
