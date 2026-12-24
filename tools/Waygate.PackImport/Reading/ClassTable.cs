using System.Text.RegularExpressions;
using Waygate.PackImport.Markup;

namespace Waygate.PackImport.Reading;

internal sealed partial class ClassTable(MarkdownTable table)
{
    private const int Levels = 20;

    private readonly Dictionary<int, IReadOnlyList<string>> rows = table.Rows
        .Where(r => Names.Number(Ordinal().Match(r[0]).Value) is not null)
        .GroupBy(r => Names.Number(Ordinal().Match(r[0]).Value)!.Value)
        .ToDictionary(g => g.Key, g => g.First());

    public IReadOnlyList<string> Headers => table.Headers;

    public int LevelCount => this.rows.Count;

    public IReadOnlyList<int> Numbers(Func<string, bool> column) => table.Column(column) is >= 0 and var index ? this.Numbers(index) : [];

    // A level row that jumps ahead of its successor is a slip in the source table; known counts never fall again.
    public int[] KnownCounts(Func<string, bool> column)
    {
        var counts = this.Numbers(column).ToArray();
        for (var i = counts.Length - 2; i >= 0; i--)
        {
            counts[i] = Math.Min(counts[i], counts[i + 1]);
        }

        for (var i = 1; i < counts.Length; i++)
        {
            counts[i] = Math.Max(counts[i], counts[i - 1]);
        }

        return counts;
    }

    public IReadOnlyList<IReadOnlyList<int>> SpellSlots()
    {
        var columns = Enumerable.Range(1, 9).Select(l => table.Column(h => Ordinal().Match(h).Value == l.ToString(System.Globalization.CultureInfo.InvariantCulture) && h.Length <= 4)).Where(c => c >= 0).ToList();
        if (columns.Count > 0)
        {
            var perColumn = columns.Select(this.Numbers).ToList();
            return [.. Enumerable.Range(0, Levels).Select(l => perColumn.Select(c => c[l]).ToList())];
        }

        var counts = this.Numbers(h => h.Contains("Slots", StringComparison.OrdinalIgnoreCase));
        var slotLevels = this.Numbers(h => h.Contains("Slot Level", StringComparison.OrdinalIgnoreCase));
        return counts.Count == 0 ? [] : [.. counts.Zip(slotLevels, (count, level) => Enumerable.Range(1, slotLevels.Max()).Select(l => l == level ? count : 0).ToList())];
    }

    public IReadOnlyList<(int Level, string Name)> Features()
    {
        var index = table.Column(h => h.StartsWith("Features", StringComparison.OrdinalIgnoreCase));
        return
        [
            .. this.rows.OrderBy(r => r.Key).SelectMany(r => FeatureSeparator().Split(MarkdownTable.Cell(r.Value, index)).Select(n => (r.Key, n.Trim()))).Where(f => f.Item2.Any(char.IsLetter)),
        ];
    }

    [GeneratedRegex(@"^\d+")]
    private static partial Regex Ordinal();

    [GeneratedRegex(@"\d+")]
    private static partial Regex Leading();

    [GeneratedRegex(@",(?![^(]*\))")]
    private static partial Regex FeatureSeparator();

    private IReadOnlyList<int> Numbers(int column) =>
        [.. Enumerable.Range(1, Levels).Select(l => this.rows.TryGetValue(l, out var row) ? Names.Number(Leading().Match(MarkdownTable.Cell(row, column)).Value) ?? 0 : 0)];
}
