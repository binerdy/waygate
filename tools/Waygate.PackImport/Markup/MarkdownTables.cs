using System.Text.RegularExpressions;

namespace Waygate.PackImport.Markup;

internal static partial class MarkdownTables
{
    public static List<MarkdownTable> Read(IReadOnlyList<string> lines)
    {
        var tables = new List<MarkdownTable>();
        var block = new List<string>();
        foreach (var line in lines.Append(string.Empty))
        {
            if (IsRow(line))
            {
                block.Add(line);
                continue;
            }

            if (block.Count > 1)
            {
                tables.Add(new MarkdownTable(Cells(block[0]), [.. block.Skip(1).Where(l => !Separator().IsMatch(l)).Select(Cells)]));
            }

            block.Clear();
        }

        return tables;
    }

    // Homebrewery accepts separator rows that are missing or too short; strict Markdown readers do not.
    public static string Normalized(string text)
    {
        var result = new List<string>();
        var width = 0;
        var isHeader = false;
        foreach (var line in text.Split('\n'))
        {
            if (!IsRow(line))
            {
                width = 0;
                result.Add(line);
                continue;
            }

            if (width == 0)
            {
                width = Math.Max(1, Cells(line).Count);
                isHeader = true;
                result.Add(Row(Cells(line)));
                result.Add(Row(Enumerable.Repeat("---", width)));
                continue;
            }

            if (!(isHeader && Separator().IsMatch(line)))
            {
                result.Add(Row(Cells(line)));
            }

            isHeader = false;
        }

        return string.Join('\n', result);
    }

    public static IReadOnlyList<string> Cells(string line)
    {
        var inner = line.Trim();
        inner = inner.StartsWith('|', StringComparison.Ordinal) ? inner[1..] : inner;
        inner = inner.EndsWith('|', StringComparison.Ordinal) ? inner[..^1] : inner;
        return [.. inner.Split('|').Select(c => c.Trim())];
    }

    private static bool IsRow(string line) => line.TrimStart().StartsWith('|', StringComparison.Ordinal);

    private static string Row(IEnumerable<string> cells) => $"| {string.Join(" | ", cells)} |";

    [GeneratedRegex(@"^[\s|:\-]+$")]
    private static partial Regex Separator();
}
